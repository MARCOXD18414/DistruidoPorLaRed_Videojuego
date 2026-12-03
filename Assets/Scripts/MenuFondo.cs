using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Menú principal "vivo" con la imagen de Marco (StreamingAssets/fondo_menu.png).
// Todo se mueve a la vez, como un fondo animado:
//  - El shader MenuVivo usa un mapa de zonas (fondo_mascara.png) para mover el mar, las palmeras,
//    las redes, las nubes, la lancha, la gente del muelle y los cangrejos, y pasa un brillo por el título.
//  - Encima van las gaviotas (recortadas de la imagen), las luces del faro y de las plataformas
//    y coches cruzando el puente.
// Los botones JUGAR / OPCIONES / SALIR son zonas invisibles encima de los textos de la imagen.
public class MenuFondo : MonoBehaviour
{
    const float W = 1376f, H = 768f;   // tamaño de la imagen original

    RectTransform fondo;
    RawImage raw;
    // Animación de la pantalla de inicio hecha por Marco: cuadros en Assets/Resources/TitleLoop
    Texture2D[] cuadros;
    const float FPS = 24f;
    Material mat;
    Texture2D tex;

    // Gaviotas recortadas de la imagen: cuerpo + alas por separado para poder aletear.
    class Ave { public RectTransform rt, alas; public float vel, y, fase, x, escala, aleteo; }
    const float GW = 110f, GH = 52f, HOMBRO = 30f; // tamaño del recorte y fila donde nacen las alas
    readonly List<Ave> aves = new List<Ave>();

    class Luz { public Image img; public float periodo, fase, alfa; public bool faro; }
    readonly List<Luz> luces = new List<Luz>();

    class Coche { public RectTransform rt; public Image img; public float x, vel, carril; }
    readonly List<Coche> coches = new List<Coche>();
    readonly List<Sprite> spritesCoche = new List<Sprite>();
    float siguienteCoche;
    readonly System.Random rnd = new System.Random(7);

    // Botón señalado (0 JUGAR, 1 OPCIONES, 2 SALIR): letras amarillas + pez nadando a su lado.
    // Sprites sacados de las imágenes de Marco (StreamingAssets/Menu), en píxeles del cuadro 1280x720.
    public float pezAmplitud = 4f;       // cuánto nada de lado a lado
    public float pezVelocidad = 2.2f;    // vueltas por segundo del nado
    public float pezGiro = 6f;           // grados que se inclina
    public float pezRapidezCambio = 12f; // qué tan rápido llega al nuevo botón
    const float FW = 1280f, FH = 720f;
    static readonly Rect zonaEstados = new Rect(430, 480, 370, 178);
    static readonly Vector2[] posPez = { new Vector2(500, 495), new Vector2(462, 549), new Vector2(500, 602) };
    readonly RawImage[] estados = new RawImage[3];
    RectTransform pez;
    Vector2 pezTam, pezPos;
    int seleccion = 0;

    public static MenuFondo Crear(Transform parent, Action jugar, Action opciones, Action salir)
    {
        var root = UIKit.Stretch(UIKit.Obj("MenuFondo", parent));
        root.gameObject.AddComponent<Image>().color = Color.black;
        var m = root.gameObject.AddComponent<MenuFondo>();
        m.Construir(jugar, opciones, salir);
        return m;
    }

    void Construir(Action jugar, Action opciones, Action salir)
    {
        tex = Cargar("fondo_menu.png", false);
        fondo = UIKit.Obj("fondo", transform);
        fondo.anchorMin = fondo.anchorMax = new Vector2(0.5f, 0.5f);
        fondo.sizeDelta = new Vector2(1280, 1280 * H / W);
        var fit = fondo.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = W / H;
        raw = fondo.gameObject.AddComponent<RawImage>();
        raw.texture = tex;
        raw.raycastTarget = false;

        cuadros = Resources.LoadAll<Texture2D>("TitleLoop");
        if (cuadros != null && cuadros.Length > 0)
        {
            Array.Sort(cuadros, (a, b) => string.CompareOrdinal(a.name, b.name));
            raw.texture = cuadros[0];
            fit.aspectRatio = cuadros[0].width / (float)cuadros[0].height;
            ConstruirSeleccion();
            Zona("JUGAR", 528, 530, 780, 584, jugar, 0);
            Zona("OPCIONES", 555, 590, 815, 644, opciones, 1);
            Zona("SALIR", 600, 648, 775, 702, salir, 2);
            return;
        }
        cuadros = null;

        if (tex == null)
        {
            raw.color = new Color(0.1f, 0.2f, 0.3f);
            var t = UIKit.Label(fondo, "DESTRUIDO POR LA RED", 0, 0, 10, 10, 60, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            Region(t.rectTransform, 300, 80, 1076, 300);
        }
        else
        {
            var mascara = Cargar("fondo_mascara.png", true);
            var shader = Resources.Load<Shader>("MenuVivo");
            if (mascara != null && shader != null && shader.isSupported)
            {
                mat = new Material(shader);
                mat.SetTexture("_Mask", mascara);
                mat.SetVector("_TexSize", new Vector4(W, H, 0, 0));
                raw.material = mat;
            }
            else Debug.LogWarning("MenuVivo: sin máscara o shader, el fondo queda quieto");
        }

        // coches que cruzan el puente (detrás de las gaviotas)
        Color[] colores = { new Color(0.85f, 0.2f, 0.18f), new Color(0.95f, 0.8f, 0.2f), new Color(0.92f, 0.92f, 0.9f), new Color(0.2f, 0.45f, 0.8f), new Color(0.2f, 0.6f, 0.5f) };
        foreach (var c in colores) spritesCoche.Add(Art.CochePuente(c));
        siguienteCoche = 0f;
        NuevoCoche(160); NuevoCoche(330);

        // luces: faro (destello que gira) y focos rojos de las plataformas petroleras
        NuevaLuz(1145, 152, 34, new Color(1f, 0.95f, 0.6f), 3.2f, 0f, 0.85f, true);
        NuevaLuz(256, 176, 10, new Color(1f, 0.25f, 0.2f), 1.6f, 0f, 0.95f, false);
        NuevaLuz(1018, 163, 10, new Color(1f, 0.25f, 0.2f), 1.6f, 0.8f, 0.95f, false);

        // gaviotas (las mismas de la imagen, que ya se borraron del fondo)
        var texAlas = Cargar("gaviota_alas.png", false);
        var texCuerpo = Cargar("gaviota_cuerpo.png", false);
        if (texAlas != null && texCuerpo != null)
        {
            // empiezan donde estaban pintadas en la imagen original
            NuevaAve(texAlas, texCuerpo, 1.00f, 1111f / W, 51f / H, 0.040f, 0.0f, 7.0f);
            NuevaAve(texAlas, texCuerpo, 0.62f, 1017f / W, 132f / H, 0.028f, 1.7f, 8.2f);
            NuevaAve(texAlas, texCuerpo, 0.45f, 0.30f, 0.20f, 0.020f, 3.1f, 9.0f);
        }

        // botones invisibles sobre los textos de la imagen
        Zona("JUGAR", 528, 530, 780, 584, jugar);
        Zona("OPCIONES", 555, 590, 815, 644, opciones);
        Zona("SALIR", 600, 648, 775, 702, salir);
    }

    static float Lerp(float a, float b, double t) => a + (b - a) * (float)t;

    // Coloca un RectTransform sobre una región de la imagen (en píxeles de la imagen, origen arriba-izquierda).
    static void Region(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0 / W, 1f - y1 / H);
        rt.anchorMax = new Vector2(x1 / W, 1f - y0 / H);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    void NuevaLuz(float x, float y, float tam, Color c, float periodo, float fase, float alfa, bool faro)
    {
        var rt = UIKit.Obj("luz", fondo);
        Region(rt, x - tam, y - tam, x + tam, y + tam);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = Art.Brillo();
        img.color = new Color(c.r, c.g, c.b, 0);
        img.raycastTarget = false;
        luces.Add(new Luz { img = img, periodo = periodo, fase = fase, alfa = alfa, faro = faro });
    }

    // Puente: los coches van sobre la línea del tablero (de x 40 a x 410, ahí empieza el título)
    static float PuenteY(float x) => 104f + (x - 90f) * 0.126f;

    void NuevoCoche(float x0 = -1)
    {
        bool derecha = rnd.NextDouble() < 0.5;
        var rt = UIKit.Obj("coche", fondo);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0.5f, 0f);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = spritesCoche[rnd.Next(spritesCoche.Count)];
        img.raycastTarget = false;
        var c = new Coche
        {
            rt = rt, img = img,
            vel = (derecha ? 1 : -1) * Lerp(28, 40, rnd.NextDouble()),
            carril = derecha ? 0f : -5f,
        };
        c.x = x0 >= 0 ? x0 : (derecha ? 40f : 410f);
        foreach (var o in coches) // no encimar coches en el mismo carril
            if (o.carril == c.carril && Mathf.Abs(o.x - c.x) < 70f) { Destroy(rt.gameObject); return; }
        rt.localScale = new Vector3(derecha ? 1 : -1, 1, 1);
        coches.Add(c);
    }

    // Coloca un RectTransform en píxeles del cuadro de la animación (1280x720, origen arriba-izquierda).
    static void RegionCuadro(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = new Vector2(x / FW, 1f - (y + h) / FH);
        rt.anchorMax = new Vector2((x + w) / FW, 1f - y / FH);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Capas del botón señalado: una imagen por estado (letras amarillas) y el pez aparte para que nade.
    void ConstruirSeleccion()
    {
        string[] nombres = { "estado_jugar", "estado_opciones", "estado_salir" };
        for (int i = 0; i < 3; i++)
        {
            var t = Cargar("Menu/" + nombres[i] + ".png", false);
            if (t == null) return;
            var rt = UIKit.Obj(nombres[i], fondo);
            RegionCuadro(rt, zonaEstados.x, zonaEstados.y, zonaEstados.width, zonaEstados.height);
            estados[i] = rt.gameObject.AddComponent<RawImage>();
            estados[i].texture = t;
            estados[i].raycastTarget = false;
        }
        var tp = Cargar("Menu/pez.png", false);
        if (tp == null) return;
        pez = UIKit.Obj("pez", fondo);
        pez.anchorMin = pez.anchorMax = new Vector2(0, 1);
        pez.pivot = new Vector2(0.5f, 0.5f);
        var rp = pez.gameObject.AddComponent<RawImage>();
        rp.texture = tp;
        rp.raycastTarget = false;
        pezTam = new Vector2(tp.width, tp.height);
        pezPos = posPez[0];
        Seleccionar(0);
    }

    void Seleccionar(int i)
    {
        if (estados[0] == null) return;
        seleccion = i;
        for (int k = 0; k < 3; k++) estados[k].enabled = k == i;
    }

    void ActualizarPez(float t, float dt)
    {
        if (pez == null) return;
        pezPos = Vector2.Lerp(pezPos, posPez[seleccion], 1f - Mathf.Exp(-pezRapidezCambio * dt));
        var size = fondo.rect.size;
        float kx = size.x / FW, ky = size.y / FH;
        float ph = t * pezVelocidad * Mathf.PI * 2f;
        float nado = Mathf.Sin(ph) * pezAmplitud;
        float sube = Mathf.Sin(ph * 2f) * 1.2f;
        pez.sizeDelta = new Vector2(pezTam.x * kx, pezTam.y * ky);
        pez.anchoredPosition = new Vector2((pezPos.x + pezTam.x * 0.5f + nado) * kx, -(pezPos.y + pezTam.y * 0.5f + sube) * ky);
        pez.localRotation = Quaternion.Euler(0, 0, Mathf.Cos(ph) * pezGiro);
        pez.localScale = new Vector3(1f + 0.05f * Mathf.Cos(ph * 2f), 1f, 1f); // la cola se estira al nadar
    }

    void Zona(string n, float x0, float y0, float x1, float y1, Action accion, int indice = -1)
    {
        var rt = UIKit.Obj("btn_" + n, fondo);
        Region(rt, x0, y0, x1, y1);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = Color.white;
        var b = rt.gameObject.AddComponent<Button>();
        var cb = b.colors;
        cb.normalColor = new Color(1, 1, 1, 0);
        cb.highlightedColor = new Color(1f, 0.92f, 0.45f, 0.28f);
        cb.pressedColor = new Color(1f, 0.8f, 0.3f, 0.45f);
        cb.selectedColor = new Color(1, 1, 1, 0);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.targetGraphic = img;
        b.onClick.AddListener(() => { Sfx.ClickGlobal(); accion?.Invoke(); });
        if (indice >= 0 && estados[0] != null)
        {
            // con los sprites de selección ya no hace falta el recuadro amarillo encima
            cb.highlightedColor = cb.pressedColor = new Color(1, 1, 1, 0);
            b.colors = cb;
            var et = rt.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var e = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            e.callback.AddListener(_ => { if (seleccion != indice) { Seleccionar(indice); Sfx.ClickGlobal(); } });
            et.triggers.Add(e);
        }
        if (tex == null)
        {
            if (cuadros != null) return;
            var t = UIKit.Label(rt, n, 0, 0, 10, 10, 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            UIKit.Stretch(t.rectTransform);
        }
    }

    void NuevaAve(Texture2D alas, Texture2D cuerpo, float escala, float x, float y, float vel, float fase, float aleteo)
    {
        var rt = UIKit.Obj("gaviota", fondo);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var a = UIKit.Stretch(UIKit.Obj("alas", rt));
        a.pivot = new Vector2(0.5f, (GH - HOMBRO) / GH);
        a.offsetMin = a.offsetMax = Vector2.zero;
        var ra = a.gameObject.AddComponent<RawImage>(); ra.texture = alas; ra.raycastTarget = false;
        var c = UIKit.Stretch(UIKit.Obj("cuerpo", rt));
        var rc = c.gameObject.AddComponent<RawImage>(); rc.texture = cuerpo; rc.raycastTarget = false;
        aves.Add(new Ave { rt = rt, alas = a, escala = escala, x = x, y = y, vel = vel, fase = fase, aleteo = aleteo });
    }

    static Texture2D Cargar(string archivo, bool lineal)
    {
        try
        {
            string ruta = Path.Combine(Application.streamingAssetsPath, archivo);
            if (!File.Exists(ruta)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, lineal);
            t.LoadImage(File.ReadAllBytes(ruta));
            t.filterMode = FilterMode.Bilinear;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }
        catch { return null; }
    }

    void Update()
    {
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        if (fondo == null) return;
        if (cuadros != null) { raw.texture = cuadros[(int)(t * FPS) % cuadros.Length]; ActualizarPez(t, dt); return; }

        fondo.localScale = Vector3.one * (1.01f + 0.012f * Mathf.Sin(t * 0.25f));
        if (mat != null) mat.SetFloat("_T", t);

        var size = fondo.rect.size;
        float k = size.x / W;

        // luces
        foreach (var l in luces)
        {
            float ph = ((t + l.fase) % l.periodo) / l.periodo;
            float a = l.faro
                ? Mathf.Pow(Mathf.Max(0, Mathf.Sin(ph * Mathf.PI * 2f)), 3f) // destello del faro
                : (ph < 0.5f ? 1f : 0.15f);                                // foco que parpadea
            l.img.color = new Color(l.img.color.r, l.img.color.g, l.img.color.b, a * l.alfa);
            float s = l.faro ? 0.7f + 0.6f * a : 1f;
            l.img.rectTransform.localScale = new Vector3(s, s, 1);
        }

        // coches
        siguienteCoche -= dt;
        if (siguienteCoche <= 0) { NuevoCoche(); siguienteCoche = Lerp(4f, 8f, rnd.NextDouble()); }
        for (int i = coches.Count - 1; i >= 0; i--)
        {
            var c = coches[i];
            c.x += c.vel * dt;
            if (c.x < 30 || c.x > 415) { Destroy(c.rt.gameObject); coches.RemoveAt(i); continue; }
            float fade = Mathf.Clamp01(Mathf.Min(c.x - 30f, 415f - c.x) / 25f);
            c.img.color = new Color(1, 1, 1, fade);
            c.rt.sizeDelta = new Vector2(39, 18) * k;
            float bache = (Mathf.Floor(t * 8f + i) % 2) * 0.6f; // pequeño rebote estilo pixel
            c.rt.anchoredPosition = new Vector2(c.x * k, -(PuenteY(c.x) + c.carril - bache) * k);
        }

        // gaviotas
        foreach (var a in aves)
        {
            // vuelan hacia la izquierda (hacia donde mira la cabeza)
            a.x -= a.vel * dt;
            if (a.x < -0.12f) a.x = 1.12f;

            // ciclo: aletea unos segundos y luego planea
            float ciclo = (t + a.fase * 3f) % a.aleteo;
            bool planea = ciclo > a.aleteo * 0.62f;
            float ph = (t + a.fase) * (5.5f + a.escala * 1.5f) * Mathf.PI;
            float abierto = (Mathf.Cos(ph) + 1f) * 0.5f;              // 1 = alas arriba, 0 = alas abajo
            float sy = planea ? 0.78f + 0.05f * Mathf.Sin(t * 2f + a.fase) : Mathf.Lerp(-0.7f, 1f, abierto);
            float sx = 1f - 0.12f * (1f - Mathf.Abs(sy));
            a.alas.localScale = new Vector3(sx, sy, 1);

            float bob = planea ? Mathf.Sin(t * 1.4f + a.fase) * 3f : -Mathf.Sin(ph) * 2.5f; // el cuerpo sube al bajar las alas
            float y = a.y + Mathf.Sin(t * 0.6f + a.fase) * 0.012f;
            a.rt.sizeDelta = new Vector2(GW, GH) * k * a.escala;
            a.rt.anchoredPosition = new Vector2(a.x * size.x, -y * size.y + bob * k * a.escala);
            a.rt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.9f + a.fase) * 3f);
        }
    }
}
