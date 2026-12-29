// A small glowing mark that shows through whatever is in front of it: the prolines of the stabilized SARS-CoV-2 spike in
// the Spike movie (TunnelSpike), which lie inside the spike under its S1 cap. Unlit, see-through by _BaseColor's alpha,
// drawn after the see-through things and never hidden by depth.
Shader "Tunnel/Glow Through"
{
    Properties
    {
        _BaseColor("Colour (alpha: how much of it shows)", Color) = (1, 0.25, 0.85, 0.9)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite Off
            ZTest Always
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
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
                half rim : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 toEye = normalize(GetWorldSpaceViewDir(positionWS));
                output.rim = saturate(dot(normalize(normalWS), toEye));
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // brightest in the middle, softer to its edge, so it reads as a glowing ball
                half k = 0.45h + 0.55h * input.rim;
                return half4(_BaseColor.rgb * (0.7h + 0.5h * input.rim), _BaseColor.a * k);
            }
            ENDHLSL
        }
    }
}
