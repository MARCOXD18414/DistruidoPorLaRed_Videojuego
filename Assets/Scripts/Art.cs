using System.Collections.Generic;
using UnityEngine;

// Todo el arte del juego se dibuja aquí por código: pixel art con contorno oscuro y sombreado.
// Escala común: 24 píxeles = 1 unidad del mundo (casi todo se usa a escala 1).
// Para cambiar un sprite por arte hecho a mano, basta con regresar un Sprite importado en su función.
public static class Art
{
    public const float PPU = 24f;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    static readonly Color OUT = Hex("#2A1C14");       // contorno cálido
    static readonly Color OUTFRIO = Hex("#1F2A36");   // contorno para peces y agua

    // ================================================================ utilidades
    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
    static Color Dk(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a);
    static Color Lt(Color c, float f) => Color.Lerp(c, Color.white, f);

    static Texture2D NewTex(int w, int h, bool point = true)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels32(new Color32[w * h]);
        return t;
    }

    static Sprite Finish(string key, Texture2D t, Vector2 pivot, Color? contorno = null, float ppu = PPU, bool fullRect = false)
    {
        if (contorno.HasValue) Outline(t, contorno.Value);
        t.Apply();
        var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, ppu, 0,
            fullRect ? SpriteMeshType.FullRect : SpriteMeshType.Tight);
        s.name = key;
        cache[key] = s;
        return s;
    }

    static void P(Texture2D t, int x, int y, Color c) { if (x >= 0 && y >= 0 && x < t.width && y < t.height) t.SetPixel(x, y, c); }

    static void R(Texture2D t, int x, int y, int w, int h, Color c)
    {
        for (int i = x; i < x + w; i++) for (int j = y; j < y + h; j++) P(t, i, j, c);
    }

    static void E(Texture2D t, float cx, float cy, float rx, float ry, Color c)
    {
        for (int i = 0; i < t.width; i++)
            for (int j = 0; j < t.height; j++)
            {
                float dx = (i + 0.5f - cx) / rx, dy = (j + 0.5f - cy) / ry;
                if (dx * dx + dy * dy <= 1f) t.SetPixel(i, j, c);
            }
    }

    static void Tri(Texture2D t, Vector2 a, Vector2 b, Vector2 c, Color col)
    {
        int minX = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), maxX = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
        int minY = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), maxY = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
        for (int i = minX; i <= maxX; i++)
            for (int j = minY; j <= maxY; j++)
            {
                var p = new Vector2(i + 0.5f, j + 0.5f);
                float d1 = S(p, a, b), d2 = S(p, b, c), d3 = S(p, c, a);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(neg && pos)) P(t, i, j, col);
            }
    }
    static float S(Vector2 p1, Vector2 p2, Vector2 p3) => (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);

    // Pinta un contorno de 1px alrededor de todo lo opaco.
    static void Outline(Texture2D t, Color c)
    {
        int w = t.width, h = t.height;
        var px = t.GetPixels();
        var res = (Color[])px.Clone();
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (px[y * w + x].a > 0.1f) continue;
                bool vecino = (x > 0 && px[y * w + x - 1].a > 0.5f) || (x < w - 1 && px[y * w + x + 1].a > 0.5f) ||
                              (y > 0 && px[(y - 1) * w + x].a > 0.5f) || (y < h - 1 && px[(y + 1) * w + x].a > 0.5f);
                if (vecino) res[y * w + x] = c;
            }
        t.SetPixels(res);
    }

    static bool Get(string key, out Sprite s) => cache.TryGetValue(key, out s);

    // ================================================================ primitivas
    public static Sprite Square
    {
        get
        {
            if (Get("sq", out var s)) return s;
            var t = NewTex(4, 4); R(t, 0, 0, 4, 4, Color.white);
            return Finish("sq", t, new Vector2(0.5f, 0.5f), null, 4, true);
        }
    }

    public static Sprite Circle
    {
        get
        {
            if (Get("circle", out var s)) return s;
            var t = NewTex(64, 64, false); E(t, 32, 32, 31, 31, Color.white);
            return Finish("circle", t, new Vector2(0.5f, 0.5f), null, 64);
        }
    }

    // ================================================================ texturas de fondo (se repiten)
    public static Sprite Tile(string tipo)
    {
        string key = "tile_" + tipo;
        if (Get(key, out var s)) return s;
        const int N = 24;
        var t = NewTex(N, N);
        var rnd = new System.Random(tipo.GetHashCode());
        switch (tipo)
        {
            case "agua":
            {
                // claro a propósito: se tiñe con el color de la calidad del agua
                var a = Hex("#D7EEFA"); var b = Hex("#C6E3F5"); var brillo = Color.white;
                R(t, 0, 0, N, N, a);
                for (int k = 0; k < 10; k++) { int x = rnd.Next(N), y = rnd.Next(N); for (int i = 0; i < 5; i++) P(t, (x + i) % N, y, b); }
                for (int k = 0; k < 5; k++) { int x = rnd.Next(N), y = rnd.Next(N), l = rnd.Next(2, 5); for (int i = 0; i < l; i++) P(t, (x + i) % N, y, brillo); }
                break;
            }
            case "tablones":
            {
                Color[] tonos = { Hex("#9A6538"), Hex("#8C5A31"), Hex("#A26C3D"), Hex("#93603A") };
                var junta = Hex("#4E301B");
                for (int fila = 0; fila < 4; fila++)
                {
                    var c = tonos[fila];
                    R(t, 0, fila * 6, N, 6, c);
                    R(t, 0, fila * 6, N, 1, junta);
                    R(t, 0, fila * 6 + 5, N, 1, Lt(c, 0.12f));
                    int corte = (fila * 9 + 5) % N;
                    R(t, corte, fila * 6, 1, 6, junta);
                    P(t, (corte + 2) % N, fila * 6 + 3, Dk(c, 0.6f));
                    for (int k = 0; k < 3; k++) { int x = rnd.Next(N); R(t, x, fila * 6 + 2 + rnd.Next(2), 3, 1, Dk(c, 0.85f)); }
                }
                break;
            }
            case "arena":
            {
                R(t, 0, 0, N, N, Hex("#E4CF9C"));
                for (int k = 0; k < 40; k++) P(t, rnd.Next(N), rnd.Next(N), k % 2 == 0 ? Hex("#D6BE88") : Hex("#EFDFB6"));
                for (int k = 0; k < 3; k++) { int x = rnd.Next(N), y = rnd.Next(N); P(t, x, y, Hex("#B79D6B")); P(t, (x + 1) % N, y, Hex("#C9B07B")); }
                break;
            }
            case "piso":
            {
                var baseC = Hex("#C3C8C9"); var junta = Hex("#9AA1A4");
                R(t, 0, 0, N, N, baseC);
                R(t, 0, 0, N, 1, junta); R(t, 0, 12, N, 1, junta);
                R(t, 0, 0, 1, 12, junta); R(t, 12, 0, 1, 12, junta);
                R(t, 6, 12, 1, 12, junta); R(t, 18, 12, 1, 12, junta);
                for (int k = 0; k < 14; k++) P(t, rnd.Next(N), rnd.Next(N), Lt(baseC, 0.25f));
                break;
            }
            case "muro":
            {
                for (int x = 0; x < N; x += 6)
                {
                    var c = (x / 6) % 2 == 0 ? Hex("#C7A273") : Hex("#BA9466");
                    R(t, x, 0, 6, N, c);
                    R(t, x, 0, 1, N, Hex("#7D5C3A"));
                    R(t, x + 1, 0, 1, N, Lt(c, 0.15f));
                    P(t, x + 3, rnd.Next(N), Dk(c, 0.8f));
                    P(t, x + 2, rnd.Next(N), Dk(c, 0.8f));
                }
                break;
            }
            case "asfalto":
            {
                R(t, 0, 0, N, N, Hex("#4A4D52"));
                for (int k = 0; k < 30; k++) P(t, rnd.Next(N), rnd.Next(N), k % 2 == 0 ? Hex("#55585E") : Hex("#3F4247"));
                break;
            }
            case "pasto":
            {
                R(t, 0, 0, N, N, Hex("#6FA84E"));
                for (int k = 0; k < 30; k++) { int x = rnd.Next(N), y = rnd.Next(N); P(t, x, y, Hex("#88C25E")); P(t, x, (y + 1) % N, Hex("#5C9142")); }
                break;
            }
        }
        t.wrapMode = TextureWrapMode.Repeat;
        return Finish(key, t, new Vector2(0.5f, 0.5f), null, PPU, true);
    }

    // ================================================================ peces
    // Mojarra: plateada, con barras verticales oscuras, aleta dorsal espinosa.
    public static Sprite Mojarra
    {
        get
        {
            if (Get("mojarra", out var s)) return s;
            var t = NewTex(30, 16);
            var lomo = Hex("#71859A"); var medio = Hex("#B4C2CF"); var panza = Hex("#E6ECF1");
            // cola
            Tri(t, new Vector2(21, 8), new Vector2(29, 14), new Vector2(29, 2), Hex("#8597AA"));
            R(t, 27, 6, 3, 4, Color.clear);
            // aleta dorsal
            Tri(t, new Vector2(7, 11), new Vector2(19, 11), new Vector2(10, 15), Hex("#5E7085"));
            for (int x = 9; x <= 17; x += 3) P(t, x, 13, Hex("#8597AA"));
            // aleta anal
            Tri(t, new Vector2(13, 4), new Vector2(19, 4), new Vector2(16, 1), Hex("#7E90A4"));
            // cuerpo
            for (int x = 0; x < 30; x++)
                for (int y = 0; y < 16; y++)
                {
                    float dx = (x + 0.5f - 12f) / 10.5f, dy = (y + 0.5f - 8f) / 5.2f;
                    if (dx * dx + dy * dy > 1f) continue;
                    t.SetPixel(x, y, y >= 10 ? lomo : y >= 6 ? medio : panza);
                }
            // barras de la mojarra
            foreach (int bx in new[] { 9, 12, 15, 18 })
                for (int y = 5; y <= 12; y++) { var c = t.GetPixel(bx, y); if (c.a > 0.5f) t.SetPixel(bx, y, Dk(c, 0.72f)); }
            // brillo
            R(t, 6, 10, 9, 1, Lt(lomo, 0.35f));
            // agalla, ojo y boca
            for (int y = 5; y <= 10; y++) P(t, 7, y, Dk(medio, 0.75f));
            R(t, 3, 8, 2, 2, Color.white); P(t, 3, 8, Color.black);
            P(t, 1, 7, Dk(lomo, 0.6f));
            return Finish("mojarra", t, new Vector2(0.5f, 0.5f), OUTFRIO);
        }
    }

    public static Sprite Viscera(int variante)
    {
        string key = "visc" + variante;
        if (Get(key, out var s)) return s;
        var t = NewTex(14, 11);
        var rnd = new System.Random(variante * 31 + 7);
        E(t, 7, 5, 6, 4.2f, Hex("#7A1F24"));
        E(t, 6, 6, 4, 2.6f, Hex("#9E2D31"));
        for (int k = 0; k < 3; k++) E(t, rnd.Next(3, 11), rnd.Next(3, 8), 1.6f, 1.2f, k == 0 ? Hex("#6B3A6E") : Hex("#B8473F"));
        P(t, 5, 7, Hex("#F2B6B0")); P(t, 6, 7, Hex("#E58C86"));
        return Finish(key, t, new Vector2(0.5f, 0.15f), Hex("#3A0E10"));
    }

    // ================================================================ barcos
    static void Casco(Texture2D t, Color casco, Color franja, Color filo, Color fondo)
    {
        int deck = 13;
        for (int y = 2; y <= deck; y++)
        {
            int xl = 1 + Mathf.RoundToInt((deck - y) * 0.75f + (y < 5 ? (5 - y) * 1.2f : 0));
            int xr = 57 - (y < 4 ? (4 - y) * 2 : 0);
            for (int x = xl; x <= xr; x++)
            {
                Color c = y <= 3 ? fondo : y >= deck - 1 ? filo : (y == 7 || y == 8) ? franja : (y <= 5 ? Dk(casco, 0.85f) : casco);
                P(t, x, y, c);
            }
        }
        // interior de madera visto desde arriba
        var madera = Hex("#8D5C34");
        R(t, 7, deck + 1, 49, 3, madera);
        for (int x = 9; x < 56; x += 6) R(t, x, deck + 1, 1, 3, Dk(madera, 0.7f));
        R(t, 6, deck + 4, 51, 1, filo);
        R(t, 20, deck + 1, 3, 3, Dk(madera, 0.8f));
        R(t, 38, deck + 1, 3, 3, Dk(madera, 0.8f));
    }

    public static Sprite Lancha
    {
        get
        {
            if (Get("lancha", out var s)) return s;
            var t = NewTex(66, 26);
            Casco(t, Hex("#EEE7D6"), Hex("#2F6EA5"), Hex("#E08A2E"), Hex("#C0502B"));
            // motor fuera de borda
            R(t, 58, 9, 5, 9, Hex("#3A3F45"));
            R(t, 59, 16, 3, 1, Hex("#6B737C"));
            R(t, 60, 2, 1, 7, Hex("#2B2F33"));
            R(t, 59, 1, 3, 2, Hex("#2B2F33"));
            return Finish("lancha", t, new Vector2(0.5f, 0.15f), OUT);
        }
    }

    public static Sprite LanchaInspeccion
    {
        get
        {
            if (Get("inspeccion", out var s)) return s;
            var t = NewTex(66, 32);
            Casco(t, Hex("#2E7D4F"), Color.white, Hex("#F2F2F2"), Hex("#1E4F33"));
            R(t, 22, 15, 20, 10, Hex("#F4F4F0"));
            R(t, 22, 24, 20, 1, Hex("#BFC4C7"));
            R(t, 25, 18, 5, 4, Hex("#7FB3D5")); R(t, 33, 18, 5, 4, Hex("#7FB3D5"));
            P(t, 25, 21, Color.white); P(t, 33, 21, Color.white);
            R(t, 29, 25, 3, 2, Hex("#E74C3C")); R(t, 32, 25, 3, 2, Hex("#3498DB"));
            R(t, 58, 9, 5, 9, Hex("#3A3F45"));
            R(t, 60, 2, 1, 7, Hex("#2B2F33"));
            return Finish("inspeccion", t, new Vector2(0.5f, 0.15f), OUT);
        }
    }

    // ================================================================ utilería
    public static Sprite Caja
    {
        get
        {
            if (Get("caja", out var s)) return s;
            var t = NewTex(18, 16);
            var c = Hex("#9C6B3C");
            R(t, 1, 1, 16, 13, c);
            R(t, 1, 13, 16, 1, Lt(c, 0.2f));
            R(t, 1, 5, 16, 1, Dk(c, 0.65f)); R(t, 1, 9, 16, 1, Dk(c, 0.65f));
            R(t, 1, 1, 2, 13, Dk(c, 0.8f)); R(t, 15, 1, 2, 13, Dk(c, 0.8f));
            R(t, 1, 1, 16, 1, Dk(c, 0.6f));
            // mojarras asomando
            var pez = Hex("#B4C2CF");
            for (int k = 0; k < 4; k++)
            {
                int x = 3 + k * 3;
                R(t, x, 14, 2, 1, pez); P(t, x, 15, Hex("#71859A")); P(t, x + 1, 15, pez);
            }
            return Finish("caja", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    public static Sprite Barril
    {
        get
        {
            if (Get("barril", out var s)) return s;
            var t = NewTex(16, 19);
            var m = Hex("#8B5A2B");
            for (int y = 1; y <= 16; y++)
            {
                int bulge = (y > 3 && y < 14) ? 1 : 0;
                for (int x = 2 - bulge; x <= 13 + bulge; x++)
                {
                    var c = (x % 3 == 0) ? Dk(m, 0.8f) : m;
                    if (x >= 11) c = Dk(c, 0.85f);
                    if (x <= 4) c = Lt(c, 0.12f);
                    P(t, x, y, c);
                }
            }
            R(t, 1, 4, 14, 2, Hex("#3E5C76")); R(t, 1, 12, 14, 2, Hex("#3E5C76"));
            R(t, 1, 5, 14, 1, Hex("#5F7F99"));
            E(t, 8, 16.5f, 6, 1.8f, Hex("#A46D38"));
            E(t, 8, 16.5f, 4, 1f, Hex("#B98250"));
            return Finish("barril", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    public static Sprite Costal
    {
        get
        {
            if (Get("costal", out var s)) return s;
            var t = NewTex(16, 18);
            var c = Hex("#BCA67C");
            E(t, 8, 6.5f, 6.5f, 5.8f, c);
            E(t, 6.5f, 7.5f, 3.5f, 3.5f, Lt(c, 0.15f));
            for (int k = 0; k < 6; k++) P(t, 4 + k * 2 % 9, 3 + k % 4, Dk(c, 0.82f));
            R(t, 6, 12, 4, 2, Hex("#8C7A55"));
            R(t, 5, 14, 6, 2, c);
            P(t, 7, 16, c); P(t, 8, 16, c);
            return Finish("costal", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    public static Sprite Poste
    {
        get
        {
            if (Get("poste", out var s)) return s;
            var t = NewTex(12, 24);
            var m = Hex("#6E4626");
            R(t, 2, 1, 8, 20, m);
            R(t, 2, 1, 2, 20, Lt(m, 0.15f)); R(t, 8, 1, 2, 20, Dk(m, 0.75f));
            E(t, 6, 21, 4, 1.6f, Hex("#C98D4E"));
            for (int y = 9; y <= 14; y += 2) R(t, 1, y, 10, 1, Hex("#C9A46A"));
            for (int y = 10; y <= 14; y += 2) R(t, 1, y, 10, 1, Hex("#9E7C4A"));
            return Finish("poste", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    public static Sprite Red
    {
        get
        {
            if (Get("red", out var s)) return s;
            var t = NewTex(42, 34);
            var m = Hex("#6E4626");
            R(t, 2, 1, 3, 30, m); R(t, 37, 1, 3, 30, m);
            R(t, 1, 29, 40, 3, Dk(m, 0.9f));
            var hilo = Hex("#3C5A78");
            for (int x = 6; x < 37; x += 4) for (int y = 6; y < 29; y++) P(t, x + ((y / 2) % 2), y, hilo);
            for (int y = 7; y < 29; y += 4) R(t, 5, y, 32, 1, hilo);
            for (int x = 7; x < 36; x += 8) E(t, x, 5, 1.5f, 1.5f, Hex("#E0902F"));
            return Finish("red", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    public static Sprite Tendedero
    {
        get
        {
            if (Get("tendedero", out var s)) return s;
            var t = NewTex(42, 34);
            var m = Hex("#6E4626");
            R(t, 2, 1, 3, 30, m); R(t, 37, 1, 3, 30, m);
            R(t, 1, 29, 40, 3, Dk(m, 0.9f));
            var plata = Hex("#B4C2CF"); var lomo = Hex("#71859A");
            for (int k = 0; k < 4; k++)
            {
                int x = 9 + k * 7;
                R(t, x + 1, 25, 1, 4, Hex("#3A2A1A"));
                for (int y = 11; y < 25; y++) { int w = y > 20 ? 1 : 2; R(t, x - w + 1, y, w * 2, 1, y % 3 == 0 ? Dk(plata, 0.75f) : plata); }
                R(t, x, 11, 1, 14, lomo);
                Tri(t, new Vector2(x - 2, 7), new Vector2(x + 3, 7), new Vector2(x + 0.5f, 11), Hex("#8597AA"));
            }
            return Finish("tendedero", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    public static Sprite Gaviota(int frame)
    {
        string key = "gaviota" + frame;
        if (Get(key, out var s)) return s;
        var t = NewTex(18, 14);
        E(t, 9, 5, 5, 3, Color.white);
        E(t, 13, 8, 2.5f, 2.5f, Color.white);
        P(t, 14, 8, Color.black);
        R(t, 15, 7, 2, 1, Hex("#F0A030"));
        R(t, 3, 5, 3, 1, Hex("#D8DDE2"));
        if (frame == 0) { R(t, 5, 6, 7, 2, Hex("#9AA5B0")); R(t, 4, 6, 2, 1, Hex("#2B2F33")); }
        else { Tri(t, new Vector2(6, 7), new Vector2(11, 7), new Vector2(4, 13), Hex("#9AA5B0")); P(t, 4, 12, Hex("#2B2F33")); }
        R(t, 8, 1, 1, 2, Hex("#F0A030")); R(t, 10, 1, 1, 2, Hex("#F0A030"));
        return Finish(key, t, new Vector2(0.5f, 0f), OUTFRIO);
    }

    public static Sprite Mesa
    {
        get
        {
            if (Get("mesa", out var s)) return s;
            var t = NewTex(50, 20);
            var acero = Hex("#C9D1D7");
            R(t, 3, 1, 3, 11, Hex("#7E8A94")); R(t, 44, 1, 3, 11, Hex("#7E8A94"));
            R(t, 6, 5, 38, 1, Hex("#7E8A94"));
            R(t, 1, 11, 48, 5, acero);
            R(t, 1, 11, 48, 1, Dk(acero, 0.7f));
            R(t, 1, 15, 48, 1, Lt(acero, 0.5f));
            R(t, 6, 15, 14, 3, Hex("#B98250")); R(t, 6, 17, 14, 1, Hex("#D29C66"));
            R(t, 28, 15, 7, 2, Hex("#B4C2CF")); P(t, 28, 16, Color.black); R(t, 35, 15, 2, 2, Hex("#8597AA"));
            R(t, 40, 15, 4, 1, Hex("#E0E4E8")); R(t, 39, 15, 1, 2, Hex("#2B2F33"));
            return Finish("mesa", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    public static Sprite Bote
    {
        get
        {
            if (Get("bote", out var s)) return s;
            var t = NewTex(16, 16);
            var c = Hex("#2E86C1");
            R(t, 2, 1, 12, 11, c);
            R(t, 2, 1, 3, 11, Lt(c, 0.2f)); R(t, 11, 1, 3, 11, Dk(c, 0.75f));
            R(t, 1, 11, 14, 2, Dk(c, 0.6f));
            R(t, 3, 12, 10, 1, Hex("#B4C2CF"));
            return Finish("bote", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    // ================================================================ personas
    public static Sprite Persona(Color camisa, Color pelo, bool mandil, bool sombrero, Color pantalon)
    {
        string key = "p" + ColorUtility.ToHtmlStringRGB(camisa) + ColorUtility.ToHtmlStringRGB(pelo) + mandil + sombrero + ColorUtility.ToHtmlStringRGB(pantalon);
        if (Get(key, out var s)) return s;
        var t = NewTex(18, 30);
        var piel = Hex("#C68B59"); var pielSombra = Hex("#A86F43");
        // piernas y zapatos
        R(t, 5, 3, 3, 7, pantalon); R(t, 10, 3, 3, 7, Dk(pantalon, 0.8f));
        R(t, 4, 1, 4, 2, Hex("#3A2A1F")); R(t, 10, 1, 4, 2, Hex("#3A2A1F"));
        // torso
        R(t, 4, 10, 10, 9, camisa);
        R(t, 11, 10, 3, 9, Dk(camisa, 0.8f));
        R(t, 4, 18, 10, 1, Lt(camisa, 0.15f));
        // brazos
        R(t, 2, 11, 2, 7, camisa); R(t, 14, 11, 2, 7, Dk(camisa, 0.8f));
        R(t, 2, 10, 2, 1, piel); R(t, 14, 10, 2, 1, pielSombra);
        if (mandil)
        {
            R(t, 5, 7, 8, 11, Hex("#F2F2EE"));
            R(t, 11, 7, 2, 11, Hex("#D5D8DA"));
            R(t, 5, 18, 1, 1, Hex("#F2F2EE")); R(t, 12, 18, 1, 1, Hex("#F2F2EE"));
            R(t, 7, 10, 3, 1, Hex("#B03A2E"));
        }
        // cabeza
        R(t, 7, 19, 4, 1, pielSombra);
        R(t, 5, 20, 8, 6, piel);
        R(t, 11, 20, 2, 6, pielSombra);
        P(t, 7, 23, Color.black); P(t, 10, 23, Color.black);
        R(t, 8, 21, 2, 1, pielSombra);
        if (sombrero)
        {
            R(t, 2, 25, 14, 1, pelo);
            R(t, 5, 26, 8, 3, pelo);
            R(t, 5, 26, 8, 1, Hex("#8E3B2A"));
            R(t, 5, 28, 8, 1, Lt(pelo, 0.25f));
        }
        else
        {
            R(t, 5, 25, 8, 2, pelo); R(t, 4, 22, 1, 4, pelo); R(t, 12, 24, 1, 2, pelo);
            R(t, 6, 27, 6, 1, pelo);
        }
        return Finish(key, t, new Vector2(0.5f, 0f), OUT);
    }

    public static Sprite Pancarta
    {
        get
        {
            if (Get("pancarta", out var s)) return s;
            var t = NewTex(20, 26);
            R(t, 9, 1, 2, 14, Hex("#6E4626"));
            R(t, 1, 13, 18, 11, Hex("#F4F1E8"));
            R(t, 1, 13, 18, 1, Hex("#C8C2B2"));
            R(t, 3, 19, 14, 2, Hex("#C0392B"));
            R(t, 3, 16, 9, 2, Hex("#C0392B"));
            return Finish("pancarta", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    // ================================================================ vehículos y edificios
    public static Sprite Camion
    {
        get
        {
            if (Get("camion", out var s)) return s;
            var t = NewTex(74, 36);
            var caja = Hex("#F2F4F5"); var azul = Hex("#2874A6");
            R(t, 1, 9, 47, 25, caja);
            R(t, 1, 9, 47, 2, Dk(caja, 0.8f));
            R(t, 1, 33, 47, 1, Lt(caja, 0.5f));
            R(t, 1, 15, 47, 4, azul);
            // mojarra pintada en la caja
            E(t, 22, 25, 7, 3.2f, Hex("#B4C2CF"));
            Tri(t, new Vector2(28, 25), new Vector2(33, 29), new Vector2(33, 21), Hex("#8597AA"));
            P(t, 17, 26, Color.black);
            // cabina
            R(t, 48, 9, 20, 18, azul);
            R(t, 48, 9, 20, 2, Dk(azul, 0.7f));
            R(t, 56, 18, 10, 7, Hex("#AED6F1")); R(t, 57, 23, 3, 1, Color.white);
            R(t, 68, 10, 3, 6, Hex("#5D6D7E"));
            R(t, 69, 16, 2, 3, Hex("#F7DC6F"));
            // llantas
            foreach (int cx in new[] { 12, 58 })
            {
                E(t, cx, 7, 6, 6, Hex("#1C1C1C"));
                E(t, cx, 7, 3, 3, Hex("#9AA0A6"));
                P(t, cx, 7, Hex("#5D6166"));
            }
            return Finish("camion", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    // Casa/planta de madera con techo de tejas.
    public static Sprite Edificio(string key, Color muro, Color techo, bool chimenea)
    {
        if (Get(key, out var s)) return s;
        var t = NewTex(82, 66);
        // chimenea (detrás del techo)
        if (chimenea)
        {
            R(t, 60, 44, 8, 20, Hex("#8A8F93"));
            for (int y = 46; y < 64; y += 4) R(t, 60, y, 8, 1, Hex("#6B7074"));
            R(t, 59, 62, 10, 2, Hex("#5D6166"));
        }
        // muro de tablas verticales
        for (int x = 3; x < 79; x++)
        {
            var c = ((x - 3) / 5) % 2 == 0 ? muro : Dk(muro, 0.92f);
            if ((x - 3) % 5 == 0) c = Dk(muro, 0.7f);
            for (int y = 2; y < 38; y++) P(t, x, y, c);
        }
        R(t, 3, 2, 76, 3, Dk(muro, 0.55f));
        R(t, 3, 20, 76, 2, Dk(muro, 0.65f));
        R(t, 3, 2, 3, 36, Dk(muro, 0.6f)); R(t, 76, 2, 3, 36, Dk(muro, 0.6f));
        // techo de tejas
        for (int y = 36; y < 62; y++)
        {
            int inset = Mathf.RoundToInt((y - 36) * 1.45f);
            int xl = 1 + inset, xr = 80 - inset;
            if (xr <= xl) break;
            int fila = (y - 36) / 3;
            var c = fila % 2 == 0 ? techo : Dk(techo, 0.9f);
            if ((y - 36) % 3 == 0) c = Dk(techo, 0.7f);
            for (int x = xl; x <= xr; x++) P(t, x, y, c);
        }
        R(t, 1, 36, 80, 2, Dk(techo, 0.55f));
        // ventanas
        foreach (int wx in new[] { 12, 60 })
        {
            R(t, wx - 1, 23, 12, 11, Hex("#5A3B22"));
            R(t, wx, 24, 10, 9, Hex("#8FB8DE"));
            R(t, wx, 28, 10, 1, Hex("#5A3B22")); R(t, wx + 4, 24, 1, 9, Hex("#5A3B22"));
            P(t, wx + 1, 31, Color.white); P(t, wx + 2, 31, Color.white); P(t, wx + 1, 30, Color.white);
            R(t, wx - 2, 22, 14, 1, Hex("#4A2F1C"));
        }
        // puerta
        R(t, 33, 5, 16, 24, Hex("#4A2F1C"));
        R(t, 34, 5, 14, 23, Hex("#7A4E2C"));
        R(t, 40, 5, 1, 23, Hex("#5A3B22"));
        P(t, 44, 16, Hex("#E0B050")); P(t, 37, 16, Hex("#E0B050"));
        return Finish(key, t, new Vector2(0.5f, 0f), OUT);
    }

    public static Sprite Toldo(Color a, Color b)
    {
        string key = "toldo" + ColorUtility.ToHtmlStringRGB(a);
        if (Get(key, out var s)) return s;
        var t = NewTex(50, 14);
        for (int x = 1; x < 49; x++)
        {
            var c = ((x - 1) / 6) % 2 == 0 ? a : b;
            for (int y = 4; y < 13; y++) P(t, x, y, y > 10 ? Lt(c, 0.15f) : c);
            if (((x - 1) % 6) < 4) { P(t, x, 3, c); P(t, x, 2, Dk(c, 0.85f)); }
        }
        return Finish(key, t, new Vector2(0.5f, 0f), OUT);
    }

    public static Sprite Palmera
    {
        get
        {
            if (Get("palmera", out var s)) return s;
            var t = NewTex(42, 66);
            for (int y = 1; y < 44; y++)
            {
                int x0 = 18 + Mathf.RoundToInt(Mathf.Sin(y * 0.06f) * 3f);
                var c = (y % 5 == 0) ? Hex("#5E3F24") : Hex("#8D6E4C");
                R(t, x0, y, 5, 1, c);
                P(t, x0 + 4, y, Hex("#6E5236"));
            }
            var v1 = Hex("#2E9E57"); var v2 = Hex("#1E7A43"); var v3 = Hex("#4CC277");
            Vector2 c0 = new Vector2(21, 46);
            Tri(t, c0, new Vector2(1, 36), new Vector2(5, 44), v2);
            Tri(t, c0, new Vector2(41, 36), new Vector2(37, 45), v2);
            Tri(t, c0, new Vector2(3, 54), new Vector2(10, 59), v1);
            Tri(t, c0, new Vector2(39, 55), new Vector2(32, 60), v1);
            Tri(t, c0, new Vector2(16, 65), new Vector2(26, 65), v1);
            Tri(t, c0, new Vector2(8, 50), new Vector2(14, 51), v3);
            Tri(t, c0, new Vector2(34, 51), new Vector2(28, 52), v3);
            E(t, 19, 44, 2.2f, 2.2f, Hex("#7D5A3C")); E(t, 23, 43, 2.2f, 2.2f, Hex("#6B4A30"));
            return Finish("palmera", t, new Vector2(0.5f, 0f), OUT);
        }
    }

    // ================================================================ íconos de la interfaz (16x16)
    // Cochecito visto de lado para el puente del menú (mira a la derecha)
    public static Sprite CochePuente(Color c)
    {
        string key = "coche" + ColorUtility.ToHtmlStringRGB(c);
        if (Get(key, out var s)) return s;
        var t = NewTex(15, 8);
        R(t, 1, 2, 13, 3, c);                 // carrocería
        R(t, 1, 4, 13, 1, Lt(c, 0.25f));      // brillo
        R(t, 4, 5, 7, 2, Dk(c, 0.85f));       // cabina
        R(t, 5, 5, 2, 2, Hex("#9FD8F0"));     // ventanas
        R(t, 8, 5, 2, 2, Hex("#9FD8F0"));
        P(t, 13, 3, Hex("#FFF2A0"));          // faro
        P(t, 1, 3, Hex("#C03020"));           // calavera
        R(t, 3, 1, 2, 2, Hex("#222222"));     // llantas
        R(t, 10, 1, 2, 2, Hex("#222222"));
        return Finish(key, t, new Vector2(0.5f, 0f), OUT, 8);
    }

    // Halo suave para luces (faro, focos)
    public static Sprite Brillo()
    {
        if (Get("brillo", out var s)) return s;
        var t = NewTex(32, 32, false);
        for (int x = 0; x < 32; x++)
            for (int y = 0; y < 32; y++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16, 16)) / 16f;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (0.6f + 0.4f * Mathf.Clamp01(1f - d * 3f) * 2.5f);
                t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a)));
            }
        return Finish("brillo", t, new Vector2(0.5f, 0.5f), null, 32);
    }

    public static Sprite Icono(string tipo)
    {
        string key = "ico_" + tipo;
        if (Get(key, out var s)) return s;
        var t = NewTex(16, 16);
        switch (tipo)
        {
            case "dinero":
                E(t, 8, 8, 7.5f, 7.5f, Hex("#B7950B"));
                E(t, 8, 8, 6, 6, Hex("#F4D03F"));
                R(t, 7, 3, 2, 10, Hex("#9A7D0A"));
                R(t, 5, 10, 6, 1, Hex("#9A7D0A"));
                R(t, 5, 5, 6, 1, Hex("#9A7D0A"));
                break;
            case "honor":
                E(t, 5, 10, 3.5f, 3.5f, Hex("#E74C3C"));
                E(t, 11, 10, 3.5f, 3.5f, Hex("#E74C3C"));
                Tri(t, new Vector2(1.5f, 9), new Vector2(14.5f, 9), new Vector2(8, 1), Hex("#E74C3C"));
                R(t, 4, 11, 2, 2, Hex("#F5B7B1"));
                break;
            case "agua":
                Tri(t, new Vector2(8, 16), new Vector2(3, 7), new Vector2(13, 7), Hex("#3498DB"));
                E(t, 8, 6, 5, 5, Hex("#3498DB"));
                R(t, 5, 5, 2, 3, Hex("#AED6F1"));
                break;
            case "reloj":
                E(t, 8, 8, 7.5f, 7.5f, Hex("#ECF0F1"));
                E(t, 8, 8, 6, 6, Hex("#34495E"));
                R(t, 7, 7, 2, 6, Hex("#ECF0F1"));
                R(t, 7, 7, 4, 2, Hex("#ECF0F1"));
                break;
            case "alerta":
                Tri(t, new Vector2(8, 16), new Vector2(0, 1), new Vector2(16, 1), Hex("#F39C12"));
                R(t, 7, 6, 2, 6, Hex("#1C1C1C"));
                R(t, 7, 3, 2, 2, Hex("#1C1C1C"));
                break;
        }
        return Finish(key, t, new Vector2(0.5f, 0.5f), null, 16);
    }
}
