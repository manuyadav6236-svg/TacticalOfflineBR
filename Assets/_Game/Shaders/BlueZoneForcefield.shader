Shader "TacticalBR/BlueZoneForcefield"
{
    Properties
    {
        _BaseColor ("Zone Color", Color) = (0.10, 0.56, 1.0, 0.32)
        _PulseSpeed ("Pulse Speed", Float) = 2.4
        _GridScale ("Grid Scale", Float) = 0.25
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _BaseColor;
            float _PulseSpeed;
            float _GridScale;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float scan = 0.5 + 0.5 * sin(i.worldPos.y * 0.8 - _Time.y * _PulseSpeed);
                float gridX = abs(frac(i.worldPos.x * _GridScale) - 0.5);
                float gridZ = abs(frac(i.worldPos.z * _GridScale) - 0.5);
                float lineMask = step(0.45, max(gridX, gridZ));
                float alpha = saturate(_BaseColor.a * (0.65 + scan * 0.45 + lineMask * 0.35));
                return fixed4(_BaseColor.rgb * (0.9 + scan * 0.35 + lineMask * 0.3), alpha);
            }
            ENDCG
        }
    }
    Fallback "Transparent/Diffuse"
}
