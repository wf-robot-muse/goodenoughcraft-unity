Shader "GoodEnoughCraft/GecSky"
{
    // Loop 4: gradient sky + sun disc + night stars. Colours and
    // sun direction are globals driven by GameApp.ApplyDayNight.
    Properties { }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _GecSkyTop;     // rgb zenith, a night factor
            float4 _GecSkyHorizon; // rgb horizon (matches fog)
            float4 _GecSunDir;     // xyz toward sun, w sun disc intensity
            float4 _GecSunColor;   // rgb sun tint

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS : TEXCOORD0;
            };
            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirWS = IN.positionOS.xyz;
                return OUT;
            }
            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }
            half4 Frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.dirWS);
                float h = saturate(dir.y);
                float3 col = lerp(_GecSkyHorizon.rgb, _GecSkyTop.rgb,
                                  pow(h, 0.55));
                // Below-horizon haze darkens toward ground tone.
                col = lerp(col, _GecSkyHorizon.rgb * 0.55,
                           saturate(-dir.y * 3.0));
                float sunDot = saturate(dot(dir, normalize(_GecSunDir.xyz)));
                float disc = smoothstep(0.9993, 0.9997, sunDot);
                float glow = pow(sunDot, 180.0) * 0.55 + pow(sunDot, 8.0) * 0.16;
                col += _GecSunColor.rgb * (disc * 3.0 + glow) * _GecSunDir.w;
                // Stars at night.
                float night = _GecSkyTop.a;
                if (night > 0.01 && dir.y > 0.02)
                {
                    float3 cell = floor(dir * 220.0);
                    float star = step(0.997, Hash(cell));
                    col += star * night * saturate(dir.y * 2.0) * 0.8;
                }
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
