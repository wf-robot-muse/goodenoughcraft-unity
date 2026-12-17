Shader "GoodEnoughCraft/GrayboxVertexColor"
{
    // Loop 4 (Visuals): real URP lighting. Main-light diffuse with
    // cascaded shadow attenuation, hemisphere ambient globals,
    // flashlight cone globals, specular (water glint), ore emissive,
    // alpha cutout (leaves). Vertex colour = per-vertex AO only
    // (directional face shade removed from the mesher; NdotL does it).
    // NOTE: _Gec* globals are deliberately NOT in Properties (a
    // material copy would shadow SetGlobal* — Loop 3 lesson).
    Properties
    {
        _MainTex ("Texture Atlas", 2D) = "white" {}
        _Alpha ("Alpha", Float) = 1
        _Cutoff ("Alpha Cutoff", Float) = 0
        _Specular ("Specular Strength", Float) = 0.04
        _CastShadow ("Cast Shadow", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off,0,On,1)] _ZWrite ("ZWrite", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Alpha, _Cutoff, _Specular;
            float4 _GecAmbientSky;    // rgb ambient from above, a night factor
            float4 _GecAmbientGround; // rgb ambient from below
            float4 _GecFlashPos;      // xyz position, w range
            float4 _GecFlashDir;      // xyz direction, w cos(outer)
            float4 _GecFlashColor;    // rgb colour, a intensity

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            float OreEmissiveMask(float2 uv)
            {
                // Atlas 8x4; tile coords from bottom-left.
                float2 tile = floor(uv * float2(8.0, 4.0));
                float coal = step(abs(tile.x - 6.0), 0.1) * step(abs(tile.y - 2.0), 0.1);
                float iron = step(abs(tile.x - 7.0), 0.1) * step(abs(tile.y - 2.0), 0.1);
                float gold = step(abs(tile.x - 0.0), 0.1) * step(abs(tile.y - 1.0), 0.1);
                return coal * 0.25 + iron * 0.45 + gold * 1.0;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                float alpha = tex.a * IN.color.a * _Alpha;
                clip(alpha - _Cutoff);
                float3 albedo = tex.rgb;
                float3 N = normalize(IN.normalWS) * (IS_FRONT_VFACE(facing, 1.0, -1.0));
                float ao = IN.color.r;
                float3 V = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                // Hemisphere ambient (sky/ground globals from day/night).
                float hemi = N.y * 0.5 + 0.5;
                float3 ambient = lerp(_GecAmbientGround.rgb, _GecAmbientSky.rgb, hemi);

                // Main light (sun/moon) with cascaded shadows.
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float ndotl = saturate(dot(N, mainLight.direction));
                float3 diffuse = mainLight.color * (ndotl * mainLight.shadowAttenuation);
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), 64.0) * _Specular *
                             mainLight.shadowAttenuation;
                float3 rgb = albedo * ao * (ambient + diffuse) +
                             mainLight.color * spec;

                // Flashlight cone (globals; soft falloff).
                if (_GecFlashColor.a > 0.001)
                {
                    float3 toFrag = IN.positionWS - _GecFlashPos.xyz;
                    float dist = length(toFrag);
                    float3 dir = toFrag / max(dist, 0.001);
                    float cone = dot(dir, normalize(_GecFlashDir.xyz));
                    float coneFalloff = smoothstep(_GecFlashDir.w, 0.96, cone);
                    float rangeFalloff = saturate(1.0 - dist / _GecFlashPos.w);
                    rangeFalloff *= rangeFalloff;
                    float fNdotL = saturate(dot(N, -dir));
                    float flash = coneFalloff * rangeFalloff *
                                  (0.30 + 0.70 * fNdotL) * _GecFlashColor.a;
                    // Flashlight shadow (Wade (f) 2026-12-17): the
                    // real spotlight's URP shadow attenuation blocks
                    // the cone behind walls. Low tier disables
                    // additional-light shadows; attenuation is 1.
                    #if defined(_ADDITIONAL_LIGHTS)
                    {
                        float flashShadow = 1.0;
                        uint lightCount = GetAdditionalLightsCount();
                        for (uint li = 0u; li < lightCount; li++)
                        {
                            Light addLight = GetAdditionalLight(
                                li, IN.positionWS, half4(1, 1, 1, 1));
                            flashShadow = min(flashShadow,
                                addLight.shadowAttenuation);
                        }
                        flash *= flashShadow;
                    }
                    #endif
                    rgb += albedo * ao * _GecFlashColor.rgb * flash;
                    float3 fH = normalize(-dir + V);
                    rgb += _GecFlashColor.rgb * flash *
                           pow(saturate(dot(N, fH)), 64.0) * _Specular * 2.0;
                }

                // Ore glint, strongest at night / in caves.
                float ore = OreEmissiveMask(IN.uv);
                rgb += albedo * ore * (0.10 + 0.55 * _GecAmbientSky.a);

                // Water fresnel: more opaque/reflective at grazing angles.
                if (_Specular > 0.5)
                {
                    float fres = pow(1.0 - saturate(dot(N, V)), 3.0);
                    alpha = saturate(alpha + fres * 0.35);
                    rgb += _GecAmbientSky.rgb * fres * 0.25;
                }

                rgb = MixFog(rgb, IN.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Alpha, _Cutoff, _CastShadow;
            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };
            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 positionCS = TransformWorldToHClip(
                    ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, positionCS.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = positionCS;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                clip(_CastShadow - 0.5);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                clip(tex.a * IN.color.a * _Alpha - max(_Cutoff, 0.5));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Alpha, _Cutoff;
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv; OUT.color = IN.color;
                return OUT;
            }
            half4 Frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                clip(tex.a * IN.color.a * _Alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Alpha, _Cutoff;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; float3 normalWS : TEXCOORD1; };
            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv; OUT.color = IN.color;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 Frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                clip(tex.a * IN.color.a * _Alpha - _Cutoff);
                float3 n = normalize(IN.normalWS);
                return half4(n * 0.5 + 0.5, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
