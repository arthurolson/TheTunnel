// One phase of a molecular orbital in the Atorvastatin orbitals movie (TunnelOrbitals): a see-through, lit surface in
// the phase's colour (blue where the orbital is positive, red where it is negative, as in Mol*), more opaque toward its
// outline (as Mol*'s x-ray shading), so the lobes' shapes read and the ball-and-stick model shows through them.
// First a pass that only writes depth, then the colour, so only the nearest layer of the surface is seen and folds
// behind it don't stack up into muddy patches. Blends into the frame's alpha too, so on the headset the passthrough
// behind it is dimmed as much as the colour covers it.
Shader "Tunnel/Orbital Surface"
{
    Properties
    {
        _Color("Colour", Color) = (0.2, 0.4, 1, 1)
        _Alpha("Opacity facing it", Range(0, 1)) = 0.5
        _RimAlpha("Opacity at the outline", Range(0, 1)) = 0.9
        _RimPower("Outline sharpness", Range(0.5, 8)) = 2
        _Ambient("Ambient", Range(0, 1)) = 0.45
        _Highlight("Highlight", Range(0, 2)) = 0.6
        _Shininess("Shininess", Range(2, 256)) = 64
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        // Drawn first (URP draws SRPDefaultUnlit before UniversalForward): depth only.
        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Surface"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha;
                half _RimAlpha;
                half _RimPower;
                half _Ambient;
                half _Highlight;
                half _Shininess;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                half facing = saturate(dot(n, v));
                Light light = GetMainLight();
                half diffuse = saturate(dot(n, light.direction)) * 0.6 + 0.4 * facing;
                half3 ambient = max(SampleSH(n), 0.25) * _Ambient;
                float3 h = normalize(light.direction + v);
                half highlight = pow(saturate(dot(n, h)), _Shininess) * _Highlight;
                half3 color = _Color.rgb * (ambient + light.color * diffuse) + light.color * highlight;
                half alpha = saturate(lerp(_Alpha, _RimAlpha, pow(1 - facing, _RimPower)) + highlight * 0.5);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
