// The ball-and-stick model in the Atorvastatin orbitals movie (TunnelOrbitals): each atom and each half bond in its
// element's colour (the mesh's vertex colours: carbon grey, hydrogen white, nitrogen blue, oxygen red, fluorine green),
// lit by the main light with a soft highlight and the scene's ambient light, opaque.
Shader "Tunnel/Orbital Model"
{
    Properties
    {
        _Color("Tint", Color) = (1, 1, 1, 1)
        _Ambient("Ambient", Range(0, 1)) = 0.45
        _Highlight("Highlight", Range(0, 2)) = 0.35
        _Shininess("Shininess", Range(2, 256)) = 48
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Model"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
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
                output.color = input.color * _Color;
                return output;
            }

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
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
