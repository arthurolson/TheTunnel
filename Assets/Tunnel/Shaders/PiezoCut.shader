// The Piezo channel movie (TunnelPiezo): the channel, the membrane and the ions as solid objects, lit as the Orbital
// Model is, and cut open by a plane that the Piezo menu's Cut slider moves in and out. Everything on the near side of
// _CutPlane (world: xyz the normal toward what is kept, w its offset) is cut away, and where the plane passes through
// a solid part it shows a flat face lying in the plane, as if the part were cut with a knife: through the protein,
// flat in each copy's colour; through the membrane, the bilayer itself (_Textured: its section
// texture, laid on a ribbon that follows the membrane's curve and dent).
//
// _Textured (the membrane): its lit surfaces take their colour from textures instead of the vertex colours. A vertex
// with uv.z 0 is a lipid-head sheet (uv.xy in head tiles, with a normal map, tangents along the patch's x); uv.z 1 is
// the bilayer seen edge-on (the membrane's rim and the wall round the hole: uv.x along it, uv.y 0 inner heads to 1
// outer heads).
//
// One shader, three uses, chosen by the material (TunnelPiezo makes the copies and orders them by render queue):
// - Lit (_Mode 0): the parts' outsides, cut by the plane, shaded (vertex colours times _Color). The ions use it too,
//   with the default plane, which cuts nothing.
// - Mark (_Mode 1): for one solid part, every surface behind the plane flips stencil bit 128 (no colour, no depth), so
//   where the bit ends up set the plane lies inside that part (a ray from the eye crosses its surface an odd number
//   of times behind the plane).
// - Face (_Mode 2): a quad lying in the plane, drawn where that bit is set, in _FaceColor; it clears the bit.
// Parts are marked and faced one after another, so where two overlap (each is closed on its own) both still show.
Shader "Tunnel/Piezo Cut"
{
    Properties
    {
        _Color("Tint", Color) = (1, 1, 1, 1)
        _CutPlane("Cut plane (world normal toward what is kept, offset)", Vector) = (0, 0, 0, 1)
        _Ambient("Ambient", Range(0, 1)) = 0.45
        _Highlight("Highlight", Range(0, 2)) = 0.3
        _Shininess("Shininess", Range(2, 256)) = 40
        [Enum(Lit, 0, Mark, 1, Face, 2)] _Mode("Use", Float) = 0
        _FaceColor("Cut face colour", Color) = (0.6, 0.6, 0.6, 1)
        [Toggle] _Textured("Membrane textures", Float) = 0
        _HeadTex("Lipid heads", 2D) = "white" {}
        [Normal] _HeadBump("Lipid heads' normal map", 2D) = "bump" {}
        _BumpScale("Normal map strength", Range(0, 2)) = 1
        _SectionTex("Bilayer section", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("ZTest", Float) = 4
        [Enum(Off, 0, On, 1)] _ZWrite("ZWrite", Float) = 1
        _ColorMask("Colour mask", Float) = 15
        _OffsetFactor("Depth offset factor", Float) = 0
        _OffsetUnits("Depth offset units", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp("Stencil comparison", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass("Stencil pass", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilZFail("Stencil depth fail", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Cut"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZTest [_ZTest]
            ZWrite [_ZWrite]
            ColorMask [_ColorMask]
            Offset [_OffsetFactor], [_OffsetUnits]
            Stencil
            {
                Ref 128
                ReadMask 128
                WriteMask 128
                Comp [_StencilComp]
                Pass [_StencilPass]
                ZFail [_StencilZFail]
            }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _CutPlane;
                half _Ambient;
                half _Highlight;
                half _Shininess;
                float _Mode;
                half4 _FaceColor;
                float _Textured;
                half _BumpScale;
                float _Cull;
                float _ZTest;
                float _ZWrite;
                float _ColorMask;
                float _OffsetFactor;
                float _OffsetUnits;
                float _StencilComp;
                float _StencilPass;
                float _StencilZFail;
            CBUFFER_END

            TEXTURE2D(_HeadTex); SAMPLER(sampler_HeadTex);
            TEXTURE2D(_HeadBump); SAMPLER(sampler_HeadBump);
            TEXTURE2D(_SectionTex); SAMPLER(sampler_SectionTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float3 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float3 uv : TEXCOORD3;
                half4 color : COLOR;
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
                output.tangentWS = float4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w);
                output.uv = input.uv;
                output.color = input.color * _Color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                if (_Mode > 1.5)
                {
                    // A cut face, in the plane.
                    half3 face = _Textured > 0.5 ? SAMPLE_TEXTURE2D(_SectionTex, sampler_SectionTex, input.uv.xy).rgb : _FaceColor.rgb;
                    return half4(face, 1);
                }
                clip(dot(_CutPlane.xyz, input.positionWS) + _CutPlane.w);
                if (_Mode > 0.5)
                    return 0; // a mark: only the stencil
                float3 n = normalize(input.normalWS);
                half3 albedo = input.color.rgb;
                if (_Textured > 0.5)
                {
                    if (input.uv.z < 0.5)
                    {
                        // A sheet of lipid heads: their colours, and their bumps by the normal map.
                        albedo = SAMPLE_TEXTURE2D(_HeadTex, sampler_HeadTex, input.uv.xy).rgb * _Color.rgb;
                        float3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_HeadBump, sampler_HeadBump, input.uv.xy), _BumpScale);
                        float3 t = normalize(input.tangentWS.xyz - n * dot(input.tangentWS.xyz, n));
                        float3 b = cross(n, t) * input.tangentWS.w;
                        n = normalize(bump.x * t + bump.y * b + bump.z * n);
                    }
                    else
                        albedo = SAMPLE_TEXTURE2D(_SectionTex, sampler_SectionTex, input.uv.xy).rgb * _Color.rgb;
                }
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light light = GetMainLight();
                half diffuse = saturate(dot(n, light.direction)) * 0.75 + 0.25 * saturate(dot(n, v));
                half3 ambient = max(SampleSH(n), 0.25) * _Ambient;
                float3 h = normalize(light.direction + v);
                half highlight = pow(saturate(dot(n, h)), _Shininess) * _Highlight;
                half3 color = albedo * (ambient + light.color * diffuse) + light.color * highlight;
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
