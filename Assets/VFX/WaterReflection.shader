// Spiegelbild im Wasser: gewellt, eingefärbt, nach unten ausblendend.
// Zeichnet nur unterhalb der Wasserlinie (_WaterY, wird vom Skript WaterReflection gesetzt).
Shader "RageOfTheDuckling/WaterReflection"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Tint ("Farbe", Color) = (0.6, 0.8, 0.9, 0.6)
        _WaveAmp ("Wellen-Stärke (Pixel)", Float) = 3
        _WaveFreq ("Wellen-Dichte", Float) = 18
        _WaveSpeed ("Wellen-Tempo", Float) = 2
        _WaterY ("Wasserlinie (Welt-Y)", Float) = 0
        _FadeLength ("Ausblenden nach unten (Einheiten)", Float) = 3
        _CutY ("Schnittkante (Teile, die beim Original unter Wasser sind)", Float) = 100000
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Tint;
            float _WaveAmp, _WaveFreq, _WaveSpeed, _WaterY, _FadeLength, _CutY;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // nur unter der Wasserlinie, und nur was beim Original über Wasser ist
                float depth = _WaterY - i.world.y;
                clip(min(_WaterY, _CutY) - i.world.y);

                // waagerechte Wellen: Zeilen leicht hin und her verschieben
                float wave = sin(i.world.y * _WaveFreq + _Time.y * _WaveSpeed) * _WaveAmp * _MainTex_TexelSize.x;
                fixed4 col = tex2D(_MainTex, i.uv + float2(wave, 0)) * i.color;

                col.rgb *= _Tint.rgb;
                float fade = _FadeLength > 0 ? saturate(1 - depth / _FadeLength) : 1;
                col.a *= _Tint.a * fade;
                return col;
            }
            ENDCG
        }
    }
}