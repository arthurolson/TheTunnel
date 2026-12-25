// A closed capsid's tubes drawn as snakes (the Assembly menu's Snakes, see SnakeSkins.cs), one along each loop, its head
// just behind its own tail. Every snake in the Tunnel shares one texture array: for each of 24 ranks (a loop's place by
// length, longest first, which also gives its colour), a piece of the body that repeats along it, and a head. The tubes
// are narrowed to a point at the tail, a little at the neck, and broadened at the head; between snout and tail tip there
// is nothing. _Place slides the snake along, so it crawls.
//
// Two uses, chosen by the material: in full (lit a pixel at a time, with its shine), for a capsid close up or held; and
// _SNAKE_SIMPLE, for one further off (lit at the vertices, no shine), cheaper than the plain tubes it stands in for.
Shader "Tunnel/Snake Tube"
{
    Properties
    {
        [NoScaleOffset] _Skins ("Bodies, then heads (a slice each)", 2DArray) = "" {}
        _Place ("Place along the loop, loop's length (both angstroms), tube's radius (own units), body piece's length", Vector) = (0, 1000, 0.01, 140)
        _Centre ("The capsid's centre (the tube's own frame)", Vector) = (0, 0, 0, 0)
        _Rank ("The loop's place by length (0 the longest)", Float) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.6
        [Toggle(_SNAKE_SIMPLE)] _Simple ("Simple (far off)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D_ARRAY(_Skins);
        SAMPLER(sampler_Skins);
        CBUFFER_START(UnityPerMaterial)
            float4 _Place;
            float4 _Centre;
            float _Rank;
            half _Smoothness;
            float _Simple;
        CBUFFER_END

        // SnakeSkins.cs has the same numbers and the same Width. Lengths here are the snake's own: 1 is a tenth of the
        // tube's radius (0.8 A on the 16 A tubes).
        #define UNIT 0.8
        #define RANKS 24.0
        #define GAP 9.0
        #define JAW 17.0
        #define NECK 33.0
        #define BODY 60.0
        #define HEAD 36.0
        #define JAW_WIDTH 1.22
        #define NECK_WIDTH 0.8

        // How far along its loop a place on a tube is (u: A from the tube's + end), in the snake's own lengths, not wrapped.
        float Along(float u) { return (u + _Place.x) / UNIT; }

        float Length() { return _Place.y / UNIT; }

        float Wrap(float along) { return frac(along / Length()) * Length(); }

        float Width(float along)
        {
            float x = Wrap(along);
            float tail = x - 0.5 * GAP, head = Length() - 0.5 * GAP - x;
            if (tail <= 0 || head <= 0)
                return 0;
            float width = pow(max(saturate(tail / min(0.4 * Length(), 120.0)), 1e-5), 0.7);
            if (head < JAW)
                width *= JAW_WIDTH * sqrt(max(0, 1 - pow(max(1 - head / JAW, 1e-5), 2.5)));
            else if (head < NECK)
                width *= lerp(JAW_WIDTH, NECK_WIDTH, smoothstep(JAW, NECK, head));
            else if (head < BODY)
                width *= lerp(NECK_WIDTH, 1.0, smoothstep(NECK, BODY, head));
            return width;
        }

        // Nothing is drawn between the snout and the tail tip.
        void ClipGap(float along)
        {
            float x = Wrap(along);
            clip(min(x, Length() - x) - 0.5 * GAP);
        }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // The vertex moved in towards the tube's middle line (its normal points straight out from it) and down, so a
        // thinner snake still lies on the plate. False for the flat discs that close a full tube's ends: a snake runs on
        // from tube to tube, so they are left out (their normals lie along the tube, not out from the capsid, at v = 0).
        bool Shape(Attributes input, float along, out float3 position)
        {
            position = input.positionOS.xyz;
            float3 up = normalize(position - _Centre.xyz), normal = normalize(input.normalOS);
            if (input.uv.y < 0.001 && dot(normal, up) < 0.5)
                return false;
            float thinner = _Place.z * (1 - Width(along));
            position -= normal * thinner + up * (0.5 * thinner);
            return true;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _SNAKE_SIMPLE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0; // along the loop (the snake's own lengths), and round the tube
                #if defined(_SNAKE_SIMPLE)
                half3 light : TEXCOORD1;
                #else
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float along = Along(input.uv.x);
                output.uv = float2(along, input.uv.y);
                float3 at;
                bool shown = Shape(input, along, at);
                float3 positionWS = TransformObjectToWorld(at);
                half3 normalWS = (half3)TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = shown ? TransformWorldToHClip(positionWS) : float4(2, 2, 2, 1);
                #if defined(_SNAKE_SIMPLE)
                Light main = GetMainLight();
                output.light = SampleSH(normalWS) + LightingLambert(main.color, main.direction, normalWS);
                #if defined(_ADDITIONAL_LIGHTS)
                uint lights = GetAdditionalLightsCount();
                for (uint i = 0u; i < lights; i++)
                {
                    Light light = GetAdditionalLight(i, positionWS);
                    output.light += LightingLambert(light.color * light.distanceAttenuation, light.direction, normalWS);
                }
                #endif
                #else
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                #endif
                return output;
            }

            // The snake's colour: its body's piece repeated from the tail, and its head laid over the end of it.
            half3 Skin(float2 uv)
            {
                float2 body = float2(uv.x / _Place.w, uv.y);
                half3 colour = SAMPLE_TEXTURE2D_ARRAY(_Skins, sampler_Skins, body, _Rank).rgb;
                float head = Length() - 0.5 * GAP - Wrap(uv.x);
                float2 dx = float2(ddx(uv.x) / HEAD, ddx(uv.y)), dy = float2(ddy(uv.x) / HEAD, ddy(uv.y));
                if (head < NECK)
                {
                    half3 face = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Skins, sampler_Skins, float2(clamp(1 - head / HEAD, 0.01, 0.99), uv.y), _Rank + RANKS, dx, dy).rgb;
                    colour = lerp(face, colour, (half)smoothstep(NECK - 6.0, NECK, head));
                }
                return colour;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 skin = Skin(input.uv);
                ClipGap(input.uv.x);
                #if defined(_SNAKE_SIMPLE)
                return half4(skin * input.light, 1.0h);
                #else
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = skin;
                surface.alpha = 1.0h;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1.0h;
                surface.normalTS = half3(0.0h, 0.0h, 1.0h);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = NormalizeNormalPerPixel(input.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 colour = UniversalFragmentPBR(inputData, surface);
                return half4(colour.rgb, 1.0h);
                #endif
            }
            ENDHLSL
        }

        // Its shadow and its depth, the same shape.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Varyings { float4 positionCS : SV_POSITION; float along : TEXCOORD0; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.along = Along(input.uv.x);
                float3 at;
                bool shown = Shape(input, output.along, at);
                float4 clipAt = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(at), TransformObjectToWorldNormal(input.normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                clipAt.z = min(clipAt.z, UNITY_NEAR_CLIP_VALUE);
                #else
                clipAt.z = max(clipAt.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = shown ? clipAt : float4(2, 2, 2, 1);
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                ClipGap(input.along);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Varyings { float4 positionCS : SV_POSITION; float along : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.along = Along(input.uv.x);
                float3 at;
                bool shown = Shape(input, output.along, at);
                output.positionCS = shown ? TransformObjectToHClip(at) : float4(2, 2, 2, 1);
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                ClipGap(input.along);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
