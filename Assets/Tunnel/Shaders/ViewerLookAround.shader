// The Viewer's look-around image (see LookAroundImage.cs): a series of pictures of one thing from evenly spaced angles
// round it, in a texture array. Each eye picks its own picture from where it is (its angle about the image's vertical
// axis, from _Center, _Front and _Right), so moving in front of it shows the thing from there, the two eyes see it
// from slightly different angles (depth), and two people each see it from their own place. Between two pictures it
// blends. Over an arc (_Wrap 0) the ends hold beyond it; all the way round (_Wrap 1) it wraps. Pictures have straight
// alpha: what's behind shows round the thing. The sum matches LookAroundImage.SliceFor.
Shader "Tunnel/ViewerLookAround"
{
    Properties
    {
        _Frames ("Pictures", 2DArray) = "" {}
        _Count ("Picture count", Float) = 1
        _Step ("Degrees between pictures", Float) = 1
        _Span ("Degrees covered", Float) = 90
        [Toggle] _Wrap ("All the way round", Float) = 0
        _Center ("Centre (world)", Vector) = (0, 0, 0, 0)
        _Front ("Facing (world)", Vector) = (0, 0, -1, 0)
        _Right ("Right as seen from the front (world)", Vector) = (1, 0, 0, 0)
        _Flows ("Motion maps", 2DArray) = "" {}
        _FlowRange ("Largest motion (parts of the width; 0 = no maps)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Unlit"
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma require 2darray
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_ARRAY(_Frames);
            SAMPLER(sampler_Frames);
            TEXTURE2D_ARRAY(_Flows);
            SAMPLER(sampler_linear_clamp);

            CBUFFER_START(UnityPerMaterial)
                float _Count;
                float _Step;
                float _Span;
                float _Wrap;
                float4 _Center;
                float4 _Front;
                float4 _Right;
                float _FlowRange;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float slice : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Which picture this eye sees (fractional): see LookAroundImage.SliceFor.
            float SliceFor(float3 eye)
            {
                float3 v = eye - _Center.xyz;
                float angle = degrees(atan2(dot(v, _Right.xyz), dot(v, _Front.xyz)));
                if (_Wrap > 0.5)
                {
                    float s = -angle / max(_Step, 1e-4);
                    return s - floor(s / _Count) * _Count;
                }
                return clamp((_Span * 0.5 - angle) / max(_Step, 1e-4), 0.0, _Count - 1.0);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                // _WorldSpaceCameraPos is this eye's, in a headset.
                output.slice = SliceFor(_WorldSpaceCameraPos);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float a = floor(input.slice);
                float t = input.slice - a;
                float b = a + 1.0;
                if (b > _Count - 0.5)
                    b = _Wrap > 0.5 ? 0.0 : a;
                float2 uvA = input.uv, uvB = input.uv;
                if (_FlowRange > 0.0 && b != a)
                {
                    // Where this pixel of the in-between picture was in picture a (t of the way back along b's motion
                    // toward a) and is in picture b (1 - t of the way along a's motion toward b).
                    float2 aToB = (SAMPLE_TEXTURE2D_ARRAY_LOD(_Flows, sampler_linear_clamp, input.uv, a, 0).rg * 2.0 - 1.0) * _FlowRange;
                    float2 bToA = (SAMPLE_TEXTURE2D_ARRAY_LOD(_Flows, sampler_linear_clamp, input.uv, b, 0).ba * 2.0 - 1.0) * _FlowRange;
                    uvA = input.uv + t * bToA;
                    uvB = input.uv + (1.0 - t) * aToB;
                }
                half4 p = SAMPLE_TEXTURE2D_ARRAY(_Frames, sampler_Frames, uvA, a);
                half4 q = SAMPLE_TEXTURE2D_ARRAY(_Frames, sampler_Frames, uvB, b);
                // Straight alpha in the pictures: blend them premultiplied, so a clear edge doesn't darken the other.
                half4 pp = half4(p.rgb * p.a, p.a);
                half4 qq = half4(q.rgb * q.a, q.a);
                return lerp(pp, qq, (half)t);
            }
            ENDHLSL
        }
    }
}
