// Weichgezeichneter Sprite-Shader für Vordergrund (z. B. Schilf ganz vorne vor der Kamera).
// _BlurSize = wie stark verschwommen (in Bild-Pixeln des Sprites).
// Optional: _SwayStrength > 0 lässt die Halme im Wind wiegen (unten fest, oben schwingt es).
// Für die Weichzeichnung braucht das Sprite etwas durchsichtigen Rand im Bild und Mesh Type "Full Rect",
// sonst wird die Unschärfe an den Kanten abgeschnitten.
Shader "RageOfTheDuckling/SpriteBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _BlurSize ("Unschärfe (Pixel)", Range(0, 20)) = 4
        _Tint ("Färbung (Alpha = Deckkraft)", Color) = (1,1,1,1)
        _SwayStrength ("Wind: Stärke (Einheiten)", Range(0, 0.5)) = 0
        _SwaySpeed ("Wind: Geschwindigkeit", Range(0, 5)) = 1.2
        _SwayLength ("Wind: Abstand der Böen", Range(0.1, 10)) = 2
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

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

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv    : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSize;
            fixed4 _Tint;
            float _SwayStrength, _SwaySpeed, _SwayLength;

            v2f vert (appdata v)
            {
                v2f o;
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                // Wind: oben (uv.y = 1) schwingt am meisten, unten (uv.y = 0) bleibt fest
                float wave = sin(_Time.y * _SwaySpeed + world.x / _SwayLength * 6.2832);
                world.x += wave * _SwayStrength * saturate(v.uv.y);
                o.pos = mul(UNITY_MATRIX_VP, world);
                o.uv = v.uv;
                o.color = v.color * _Tint; // Farbe aus dem Sprite Renderer mal Färbung
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // 5x5 Weichzeichner; Farben nach Deckkraft gewichtet, damit die Ränder nicht dunkel werden
                float2 stepUV = _MainTex_TexelSize.xy * (_BlurSize * 0.5);
                float3 rgb = 0;
                float alpha = 0;
                float weightSum = 0;
                [unroll] for (int y = -2; y <= 2; y++)
                {
                    [unroll] for (int x = -2; x <= 2; x++)
                    {
                        float w = exp(-(x * x + y * y) / 4.0); // Glockenkurve
                        fixed4 c = tex2D(_MainTex, i.uv + float2(x, y) * stepUV);
                        rgb += c.rgb * c.a * w;
                        alpha += c.a * w;
                        weightSum += w;
                    }
                }
                fixed4 col;
                col.rgb = alpha > 0.0001 ? rgb / alpha : 0;
                col.a = alpha / weightSum;
                return col * i.color;
            }
            ENDCG
        }
    }
}
