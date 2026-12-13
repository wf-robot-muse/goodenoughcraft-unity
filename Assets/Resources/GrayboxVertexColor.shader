Shader "GoodEnoughCraft/GrayboxVertexColor"
{
    Properties
    {
        _Alpha ("Alpha", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off,0,On,1)] _ZWrite ("ZWrite", Float) = 1
        // Globals driven from C# (GameApp day/night, PlayerController
        // flashlight). Defaults = full daylight, flashlight off, so
        // the title preview and first frames look right before the
        // first SetGlobal call. This shader is unlit by scene lights
        // by design (vertex-colour graybox); these uniforms are how
        // night and the flashlight actually affect the world.
        _GecDayTint ("Day Tint", Color) = (1,1,1,1)
        _GecFlashPos ("Flashlight Pos/Range", Vector) = (0,0,0,30)
        _GecFlashDir ("Flashlight Dir/CosOuter", Vector) = (0,0,1,0.82)
        _GecFlashColor ("Flashlight Color/Intensity", Color) = (1,0.95,0.85,0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float _Alpha;
            float4 _GecDayTint;
            float4 _GecFlashPos;   // xyz position, w range
            float4 _GecFlashDir;   // xyz direction, w cos(outer angle)
            float4 _GecFlashColor; // rgb colour, a intensity (0 = off)

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_FOG_COORDS(0)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 n = UnityObjectToWorldNormal(v.normal);
                o.worldNormal = n;
                float3 lightDir = normalize(float3(0.45, 0.8, 0.35));
                float diffuse = max(dot(n, lightDir), 0.0);
                float light = 0.62 + 0.38 * diffuse;
                o.color = fixed4(v.color.rgb * light, v.color.a * _Alpha);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 rgb = i.color.rgb * _GecDayTint.rgb;
                if (_GecFlashColor.a > 0.001)
                {
                    float3 toFrag = i.worldPos - _GecFlashPos.xyz;
                    float dist = length(toFrag);
                    float3 dir = toFrag / max(dist, 0.001);
                    float cone = dot(dir, normalize(_GecFlashDir.xyz));
                    float coneFalloff = smoothstep(_GecFlashDir.w, 0.96, cone);
                    float rangeFalloff = saturate(1.0 - dist / _GecFlashPos.w);
                    rangeFalloff *= rangeFalloff;
                    float ndotl = saturate(dot(normalize(i.worldNormal), -dir));
                    float flash = coneFalloff * rangeFalloff *
                                  (0.35 + 0.65 * ndotl) * _GecFlashColor.a;
                    rgb += i.color.rgb * _GecFlashColor.rgb * flash;
                }
                fixed4 col = fixed4(rgb, i.color.a);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
