Shader "TacticalBR/GlooEnergyShield"
{
    Properties
    {
        _BaseColor ("Polymer Shield Color", Color) = (0.16, 0.76, 0.96, 0.78)
        _CrackColor ("Energy Fracture Color", Color) = (1.0, 0.45, 0.15, 1.0)
        _DamageRatio ("Damage Ratio (0=Intact, 1=Broken)", Range(0.0, 1.0)) = 0.0
        _FresnelPower ("Edge Glow Power", Range(1.0, 6.0)) = 2.4
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _BaseColor;
            fixed4 _CrackColor;
            float _DamageRatio;
            float _FresnelPower;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = normalize(_WorldSpaceCameraPos - worldPos);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float ndotv = saturate(dot(normalize(i.worldNormal), normalize(i.viewDir)));
                float rim = pow(1.0 - ndotv, _FresnelPower);
                float pulse = 0.88 + 0.12 * sin(_Time.y * 5.0);

                // Military polymer 3-panel vertical seam lines
                float panelSeam = step(0.47, abs(frac(i.uv.x * 3.0) - 0.5));

                // Procedural energy fracture cracks scaling with _DamageRatio
                float c1 = abs(frac(i.uv.x * 7.0 + i.uv.y * 4.5 + sin(i.uv.y * 12.0) * 0.15) - 0.5);
                float c2 = abs(frac(i.uv.x * 5.0 - i.uv.y * 6.0) - 0.5);
                float crackMask = smoothstep(0.08 * _DamageRatio, 0.0, min(c1, c2)) * step(0.08, _DamageRatio);

                fixed3 baseCol = lerp(_BaseColor.rgb, _CrackColor.rgb, saturate(_DamageRatio * 0.65));
                fixed3 finalCol = baseCol * (pulse + rim * 0.85 + panelSeam * 0.25) + _CrackColor.rgb * crackMask * 1.4;
                float alpha = saturate(_BaseColor.a * (0.60 + rim * 0.55 + panelSeam * 0.2) + crackMask * 0.35);
                return fixed4(finalCol, alpha);
            }
            ENDCG
        }
    }
    Fallback "Transparent/Diffuse"
}
