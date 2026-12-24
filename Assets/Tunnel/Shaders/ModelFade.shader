// A molecule fading in or out in the Tafamidis and transthyretin movie (TunnelTransthyretin): the same look as Orbital
// Model (the mesh's vertex colours, lit by the main light), see-through by the tint's alpha. Its depth is drawn first, so
// only its near side shows and not the far side through it.
Shader "Tunnel/Model Fade"
{
    Properties
    {
        _Color("Tint (alpha: how much of it shows)", Color) = (1, 1, 1, 1)
        _Ambient("Ambient", Range(0, 1)) = 0.45
        _Highlight("Highlight", Range(0, 2)) = 0.35
        _Shininess("Shininess", Range(2, 256)) = 48
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _Ambient;
            half _Highlight;
            half _Shininess;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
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
            output.color = half4(input.color.rgb * _Color.rgb, _Color.a);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "Depth"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            half4 frag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Model"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(input.positionWS));
                Light light = GetMainLight();
                half diffuse = saturate(dot(n, light.direction)) * 0.75 + 0.25 * saturate(dot(n, v));
                half3 ambient = max(SampleSH(n), 0.25) * _Ambient;
                float3 h = normalize(light.direction + v);
                half highlight = pow(saturate(dot(n, h)), _Shininess) * _Highlight;
                half3 color = input.color.rgb * (ambient + light.color * diffuse) + light.color * highlight;
                return half4(color, input.color.a);
            }
            ENDHLSL
        }
    }
}
