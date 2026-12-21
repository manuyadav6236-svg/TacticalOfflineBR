Shader "TacticalBR/GlooEnergyShield"
{
    Properties
    {
        _BaseColor ("Shield Color", Color) = (0.18, 0.80, 1.0, 0.72)
        _FresnelPower ("Edge Glow Power", Range(1.0, 6.0)) = 2.5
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
            float _FresnelPower;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = normalize(_WorldSpaceCameraPos - worldPos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float ndotv = saturate(dot(normalize(i.worldNormal), normalize(i.viewDir)));
                float rim = pow(1.0 - ndotv, _FresnelPower);
                float pulse = 0.88 + 0.12 * sin(_Time.y * 4.5);
                float alpha = saturate(_BaseColor.a * (0.55 + rim * 0.65));
                return fixed4(_BaseColor.rgb * (pulse + rim * 0.75), alpha);
            }
            ENDCG
        }
    }
    Fallback "Transparent/Diffuse"
}
