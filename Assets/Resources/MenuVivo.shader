// Fondo del menú "vivo": anima a la vez el mar, las palmeras, las redes, las nubes,
// la lancha, la gente del muelle y los cangrejos usando un mapa de zonas (_Mask).
// _Mask: R = agua, G = palmeras/redes, B = nubes (cielo) o balanceo (resto)
Shader "LaPuntilla/MenuVivo"
{
    Properties
    {
        [PerRendererData] _MainTex ("Imagen", 2D) = "white" {}
        _Mask ("Mapa de zonas", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _TexSize ("Tamaño imagen", Vector) = (1376, 768, 0, 0)
        _T ("Tiempo", Float) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex; sampler2D _Mask;
            fixed4 _Color; float4 _TexSize; float _T;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float4 m = tex2D(_Mask, uv);
                float2 px = uv * _TexSize.xy;
                float yTop = _TexSize.y - px.y;
                float t = _T;
                float2 d = 0;

                // Mar: ondas horizontales por filas (estilo pixel) y un leve vaivén vertical
                float fila = floor(yTop / 3.0);
                float wx = sin(fila * 0.55 + t * 2.4) * 1.5 + sin(fila * 0.17 - t * 1.1) * 1.0;
                float wy = sin(px.x * 0.035 + t * 1.8) * 0.8;
                d += float2(wx, wy) * m.r;

                // Palmeras y redes: vaivén con el viento
                float viento = sin(t * 1.5 + yTop * 0.02 + px.x * 0.004) + 0.35 * sin(t * 3.7 + px.x * 0.03);
                d += float2(viento * 2.6, cos(t * 1.5 + px.x * 0.02) * 0.9) * m.g;

                // Cielo: las nubes derivan. Resto: la lancha se mece, la gente respira, los cangrejos bailan
                if (yTop < 228.0) d.x += sin(t * 0.45 + yTop * 0.03) * 4.0 * m.b;
                else              d.y += sin(t * 2.2 + px.x * 0.012) * 1.7 * m.b;

                float2 uv2 = uv - d / _TexSize.xy;
                fixed4 col = tex2D(_MainTex, uv2) * i.color;

                // Destellos que corren sobre el agua
                float g1 = saturate(sin(px.x * 0.06 + fila * 1.7 + t * 2.0));
                float g2 = saturate(sin(px.x * 0.013 - t * 0.7 + fila * 0.31));
                col.rgb += pow(g1 * g2, 10) * 0.35 * m.r;

                // Brillo que cruza el título cada pocos segundos
                if (px.x > 405 && px.x < 975 && yTop > 25 && yTop < 305)
                {
                    float sat = max(col.r, max(col.g, col.b)) - min(col.r, min(col.g, col.b));
                    float pos = fmod(t * 320.0, 2400.0) + 250.0;
                    float s = px.x + yTop * 0.5;
                    float brillo = saturate(1.0 - abs(s - pos) / 22.0);
                    col.rgb += brillo * 0.5 * step(0.35, sat);
                }
                return col;
            }
            ENDCG
        }
    }
}
