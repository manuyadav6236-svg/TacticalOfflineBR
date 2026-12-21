Shader "TacticalBR/BlueZoneForcefield"
{
    Properties
    {
        _BaseColor ("Electric Blue", Color) = (0.08, 0.58, 1.0, 0.36)
        _EdgeColor ("Lightning Arc", Color) = (0.55, 0.92, 1.0, 0.85)
        _PulseSpeed ("Pulse Speed", Float) = 3.2
        _GridScale ("Grid Scale", Float) = 0.22
        _DistortAmp ("Distortion Amp", Float) = 0.14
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
            fixed4 _EdgeColor;
            float _PulseSpeed;
            float _GridScale;
            float _DistortAmp;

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
                float wave = sin(v.vertex.y * 0.45 + _Time.y * _PulseSpeed) * _DistortAmp;
                v.vertex.xz *= (1.0 + wave * 0.008);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float scan = 0.5 + 0.5 * sin(i.worldPos.y * 0.95 - _Time.y * _PulseSpeed);
                float gridX = abs(frac(i.worldPos.x * _GridScale + sin(_Time.y + i.worldPos.y * 0.1) * 0.04) - 0.5);
                float gridZ = abs(frac(i.worldPos.z * _GridScale) - 0.5);
                float grid = step(0.46, max(gridX, gridZ));

                // Crackling vertical lightning streaks
                float boltPhase = sin(i.worldPos.x * 0.7 + i.worldPos.z * 0.7 + _Time.y * 9.5);
                float bolt = smoothstep(0.92, 0.995, boltPhase * sin(i.worldPos.y * 0.35 - _Time.y * 14.0));

                fixed3 col = lerp(_BaseColor.rgb * (0.85 + scan * 0.4), _EdgeColor.rgb * 1.4, saturate(grid * 0.45 + bolt));
                float alpha = saturate(_BaseColor.a * (0.62 + scan * 0.42) + grid * 0.22 + bolt * 0.55);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
    Fallback "Transparent/Diffuse"
}
