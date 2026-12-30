Shader "Custom/2D/SpriteWaterReflection"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.72, 0.92, 1.0, 0.56)
        _WaveAmplitude ("Wave Amplitude", Range(0, 0.05)) = 0.014
        _WaveFrequency ("Wave Frequency", Range(1, 60)) = 22.0
        _WaveSpeed ("Wave Speed", Range(0, 15)) = 3.2
        _FadeStart ("Vertical Fade Start", Range(0, 1)) = 0.14
        _FadeEnd ("Vertical Fade End", Range(0, 1)) = 0.92
        _BottomAlpha ("Bottom Min Alpha", Range(0, 1)) = 0.16
        _WaterTime ("Water Time", Float) = 0

        [HideInInspector] PixelSnap ("Pixel snap", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex ReflectionVertex
            #pragma fragment ReflectionFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _WaveAmplitude;
                float _WaveFrequency;
                float _WaveSpeed;
                half _FadeStart;
                half _FadeEnd;
                half _BottomAlpha;
                float _WaterTime;
            CBUFFER_END

            Varyings ReflectionVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 ReflectionFragment(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                // flipY 상태에서도 원본 텍스처 하단(uv.y가 작은 발쪽)이 수면과 가장 가까워 선명하게 유지됩니다.
                half fadeT = saturate((uv.y - _FadeStart) / max(0.001h, _FadeEnd - _FadeStart));
                half vFade = lerp(1.0h, _BottomAlpha, fadeT);
                half waveMask = lerp(0.30h, 1.0h, fadeT);

                float wave = sin(uv.y * _WaveFrequency + _WaterTime * _WaveSpeed) * _WaveAmplitude * waveMask;
                float2 warpedUv = float2(saturate(uv.x + wave), uv.y);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedUv);
                half4 col = tex * input.color;
                col.a *= vFade;
                return col;
            }
            ENDHLSL
        }
    }
}
