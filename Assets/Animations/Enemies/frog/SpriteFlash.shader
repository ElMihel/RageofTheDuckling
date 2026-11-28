// Sprite-Shader mit stufenlosem Treffer-Blitz.
// _FlashAmount 0 = normales Bild, 1 = komplett in _FlashColor (z. B. weiß).
// Wird von FrogEnemy und DuckController per Skript gesteuert.
Shader "RageOfTheDuckling/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _FlashColor ("Blitz-Farbe", Color) = (1,1,1,1)
        _FlashAmount ("Blitz-Stärke", Range(0,1)) = 0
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
            fixed4 _FlashColor;
            float _FlashAmount;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color; // Farbe aus dem Sprite Renderer (z. B. Rot-Färbung, Durchsichtigkeit)
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed4 col = tex * i.color;
                col.rgb = lerp(col.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                return col;
            }
            ENDCG
        }
    }
}
