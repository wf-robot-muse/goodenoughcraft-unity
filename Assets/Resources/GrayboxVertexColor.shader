Shader "GoodEnoughCraft/GrayboxVertexColor"
{
    Properties
    {
        _MainTex ("Texture Atlas", 2D) = "white" {}
        _Alpha ("Alpha", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(Off,0,On,1)] _ZWrite ("ZWrite", Float) = 1
        // NOTE: _GecDayTint / _GecFlash* are deliberately NOT declared
        // here. They are shader globals driven from C# (GameApp
        // day/night, PlayerController flashlight); declaring them in
        // Properties gives every material its own copy that shadows
        // the global, which silently disabled night + flashlight
        // (Loop 3 gate failure, verified by screenshot pixel check).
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

            sampler2D _MainTex;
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
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                // Vertex colour = directional shade x AO (mesher).
                o.color = fixed4(v.color.rgb, v.color.a * _Alpha);
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float3 albedo = tex.rgb * i.color.rgb;
                float3 rgb = albedo * _GecDayTint.rgb;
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
                    rgb += albedo * _GecFlashColor.rgb * flash;
                }
                fixed4 col = fixed4(rgb, tex.a * i.color.a);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
