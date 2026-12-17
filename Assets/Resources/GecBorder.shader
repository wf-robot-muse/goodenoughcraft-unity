Shader "GoodEnoughCraft/Border"
{
    // Minecraft-style world border wall: diagonal cyan stripes,
    // translucent, double-sided, depth-write off. In Resources so
    // it is always included in builds (URP/Unlit was stripped).
    Properties
    {
        _MainTex ("Stripe Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent"
               "RenderPipeline" = "UniversalPipeline"
               "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };
            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS =
                    TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }
            half4 Frag(Varyings IN) : SV_Target
            {
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex,
                                        IN.uv);
            }
            ENDHLSL
        }
    }
}
