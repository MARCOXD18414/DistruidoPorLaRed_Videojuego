// =====================================================================================
//  ECONOMÍA CIRCULAR EN LA PUNTILLA  —  UIController.cs
//  Toda la interfaz, construida por código encima de las imágenes de Marco
//  (posiciones en píxeles de esas imágenes, 1376 x 768; Canvas 1920x1080, Match 0.5).
//    · HUD de 4 datos siempre visible: Dinero, Comunidad, Calidad del Agua, Día.
//    · 3 apartados con pestañas que se iluminan con "!" cuando hay algo pendiente.
//    · Cada botón dice su efecto; al presionarlo sale un texto flotante con el resultado.
//    · Tarjetas (eventos del día, peces pequeños, historia) que pausan el juego.
//    · Animaciones: lancha que sale y regresa, gaviotas, pescados volando en el proceso,
//      suciedad de calle y laguna, manifestantes, máquina que aparece al comprarla.
//  Este script SOLO lee el estado del GameManager y llama a sus métodos públicos.
// =====================================================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using L = Lienzo;

public class UIController : MonoBehaviour
{
    public static UIController Instance { get; private set; }

    [Header("Animaciones")]
    public float duracionTransicion = 0.3f;
    public float duracionFlotante = 1.4f;

    [Header("Colores de resultado")]
    public Color colorBueno = new Color(0.45f, 1f, 0.45f);
    public Color colorMalo = new Color(1f, 0.42f, 0.35f);

    // ------------------------------------------------------------------ referencias
    GameManager gm; Sfx sfx;
    Canvas canvas;
    GameObject menu, opciones, comoJugar, juego, fin;
    readonly CanvasGroup[] pantallas = new CanvasGroup[3];
    public int PantallaActual { get; private set; }
    float tiempo;

    static readonly Color Amarillo = new Color(1f, 0.85f, 0.28f);
    static readonly Color Crema = new Color(0.96f, 0.9f, 0.75f);
    static readonly Color TextoOscuro = new Color(0.22f, 0.13f, 0.06f);

    // ================================================================== CICLO DE VIDA
    /// <summary>Registra la instancia única.</summary>
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    /// <summary>Construye todas las pantallas y se suscribe a los eventos del GameManager.</summary>
    void Start()
    {
        gm = GameManager.Instance;
        sfx = FindAnyObjectByType<Sfx>();
        ConstruirCanvas();
        ConstruirMenu();
        ConstruirJuego();
        ConstruirFin();
        gm.OnTarjeta += MostrarTarjeta;
        gm.OnAviso += Aviso;
        gm.OnBanner += MostrarBanner;
        gm.OnFlotanteMuelle += (s, b) => Flotante(s, b, 560, 300, 1.1f);
        gm.OnFlotanteProceso += (s, b) => Flotante(s, b, 720, 400, 1f);
        gm.OnMaquinaComprada += () => maquinaAnim = 0f;
        gm.OnFin += MostrarFin;
        gm.OnJuegoIniciado += AlIniciar;
        MostrarMenu();
    }

    /// <summary>Anima y refresca todo cada cuadro (con tiempo real, así funciona en pausa).</summary>
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        tiempo += dt;
        ActualizarTransicion(dt);
        if (juego.activeSelf)
        {
            ActualizarHud(dt);
            ActualizarPestanas();
            ActualizarMuelle(dt);
            ActualizarProceso(dt);
            ActualizarPatio(dt);
            Teclado();
        }
        ActualizarFlotantes(dt);
        ActualizarParticulas(dt);
        ActualizarModal(dt);
        ActualizarOpciones(dt);
        ActualizarFin(dt);
    }

    /// <summary>Atajos: 1/2/3 cambian de apartado, Esc pausa.</summary>
    void Teclado()
    {
        if (fin.activeSelf) return;
        if (modalAbierto) { if (Input.GetKeyDown(KeyCode.Escape) && pausaAbierta) ClicModal(true); return; }
        if (Input.GetKeyDown(KeyCode.Alpha1)) IrA(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) IrA(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) IrA(2);
        if (Input.GetKeyDown(KeyCode.Escape)) AbrirPausa();
    }

    /// <summary>Ejecuta una acción del GameManager y muestra su resultado flotando junto al botón.</summary>
    void Accion(Func<Resultado> accion, float x, float y, string sonido = null)
    {
        var r = accion();
        if (string.IsNullOrEmpty(r.texto)) return;
        Flotante(r.texto, r.bueno, x, y, 1f);
        if (r.texto.Contains("+$")) Sfx.Sonar("cobro");
        else if (!r.bueno) Sfx.Sonar(sonido != null && r.texto.StartsWith("-") ? sonido : "malo");   // tirar vísceras: sí pasó, pero cuesta
        else if (sonido != null) Sfx.Sonar(sonido);
    }

    // ================================================================== CANVAS
    /// <summary>Capa a pantalla completa que conserva la proporción de las imágenes (1376x768).</summary>
    RectTransform NuevoLienzo(string nombre, Transform padre)
    {
        var rt = (RectTransform)new GameObject(nombre, typeof(RectTransform)).transform;
        rt.SetParent(padre, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = L.W / L.H;
        return rt;
    }

    /// <summary>Canvas 1920x1080, Scale With Screen Size, Match 0.5.</summary>
    void ConstruirCanvas()
    {
        var go = new GameObject("Canvas_UI", typeof(RectTransform));
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var cs = go.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        var negro = UIKit.Stretch(UIKit.Obj("negro", go.transform)).gameObject.AddComponent<Image>();
        negro.color = Color.black;
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    // ================================================================== MENÚ / OPCIONES / CÓMO JUGAR
    Image[] barraMusica, barraEfectos;
    Text txtPantalla;
    RectTransform cursorPez;
    float cursorY = 286f, cursorObjetivo = 286f;

    /// <summary>Menú animado, Opciones (volúmenes, pantalla completa) y Cómo jugar.</summary>
    void ConstruirMenu()
    {
        menu = UIKit.Stretch(UIKit.Obj("Menu", canvas.transform)).gameObject;
        MenuFondo.Crear(menu.transform, Jugar, AbrirOpciones, () => Application.Quit());

        // ----- Opciones (imagen 02_Opciones de Marco)
        var rop = NuevoLienzo("Opciones", canvas.transform);
        opciones = rop.gameObject;
        L.Img(rop, L.S("menu_opciones.jpg"), 0, 0, L.W, L.H, "fondo");
        cursorPez = (RectTransform)L.Img(rop, L.S("cursor_pez.png"), 350, 264, 428, 308, "cursorPez").transform;
        barraMusica = Segmentos(rop, 762, 264, 1012, 306);
        barraEfectos = Segmentos(rop, 762, 340, 1012, 382);
        var bm = L.Zona(rop, 760, 260, 1014, 310, "clicMusica").gameObject;
        bm.AddComponent<Image>().color = new Color(0, 0, 0, 0);
        bm.AddComponent<ClickBarra>().alCambiar = v => { if (sfx != null) sfx.volumenMusica = v; };
        var be = L.Zona(rop, 760, 336, 1014, 386, "clicEfectos").gameObject;
        be.AddComponent<Image>().color = new Color(0, 0, 0, 0);
        be.AddComponent<ClickBarra>().alCambiar = v => { if (sfx != null) sfx.volumenEfectos = v; Sfx.ClickGlobal(); };
        txtPantalla = L.Txt(rop, 926, 412, 1004, 466, "SÍ", Color.white, TextAnchor.MiddleCenter, 0.95f);
        Fila(rop, 430, 262, 760, 310, 286, null);
        Fila(rop, 430, 336, 760, 386, 361, null);
        Fila(rop, 430, 414, 1004, 464, 439, () => { Screen.fullScreen = !Screen.fullScreen; });
        Fila(rop, 430, 490, 720, 538, 514, AbrirComoJugar);
        L.Boton(rop, 598, 674, 782, 724, () => opciones.SetActive(false), "Volver");

        // ----- Cómo jugar (pizarrón de Marco con las reglas nuevas)
        var rcj = NuevoLienzo("ComoJugar", canvas.transform);
        comoJugar = rcj.gameObject;
        L.Img(rcj, L.S("menu_comojugar.jpg"), 0, 0, L.W, L.H, "fondo");
        L.Txt(rcj, 380, 262, 700, 302, "TU CICLO", Amarillo, TextAnchor.MiddleLeft, 0.85f);
        L.Txt(rcj, 380, 306, 700, 590,
            "<color=#FFD84A>1. MUELLE</color>  Sal a pescar mojarra.\n\n" +
            "<color=#FFD84A>2. PROCESO</color>  Desviscérala: sale mojarra limpia y vísceras.\n\n" +
            "<color=#FFD84A>3. PATIO</color>  Vende la mojarra y decide qué hacer con las vísceras.\n\n" +
            "Las pestañas con <color=#FF6A50>!</color> te dicen a dónde ir.",
            Color.white, TextAnchor.UpperLeft, 0.1f).resizeTextMaxSize = Mathf.RoundToInt(21 * L.K);
        L.Txt(rcj, 716, 262, 1030, 302, "PARA GANAR", Amarillo, TextAnchor.MiddleLeft, 0.85f);
        L.Txt(rcj, 716, 306, 1030, 590,
            "Aguanta <color=#FFD84A>5 días</color> y compra la <color=#7CFF7C>máquina de composta</color>.\n\n" +
            "No dejes que lleguen a 0:\n<color=#FFD84A>Dinero</color> · <color=#7CFF7C>Comunidad</color> · <color=#7CD8FF>Agua</color>\n\n" +
            "Tirar vísceras es gratis... pero alguien lo paga. Guardarlas huele feo, y quedarte sin hacer nada también cuesta.",
            Color.white, TextAnchor.UpperLeft, 0.1f).resizeTextMaxSize = Mathf.RoundToInt(21 * L.K);
        L.Boton(rcj, 520, 676, 782, 724, () => comoJugar.SetActive(false), "Volver");
    }

    /// <summary>Barra de volumen de 12 segmentos.</summary>
    Image[] Segmentos(Transform p, float x0, float y0, float x1, float y1)
    {
        L.Caja(p, new Color(0.04f, 0.06f, 0.05f), x0 - 1, y0 - 1, x1 + 1, y1 + 1, "barraVol");
        var seg = new Image[12];
        float w = (x1 - x0) / 12f;
        for (int i = 0; i < 12; i++)
            seg[i] = L.Caja(p, Color.white, x0 + i * w + 2, y0 + 3, x0 + (i + 1) * w - 1, y1 - 3, "seg");
        return seg;
    }

    /// <summary>Fila de Opciones: mueve el cursor-pez al pasar el mouse.</summary>
    void Fila(Transform p, float x0, float y0, float x1, float y1, float yPez, Action accion)
    {
        GameObject go;
        if (accion != null) go = L.Boton(p, x0, y0, x1, y1, accion, "fila").gameObject;
        else { go = L.Zona(p, x0, y0, x1, y1, "fila").gameObject; go.AddComponent<Image>().color = new Color(0, 0, 0, 0); }
        go.AddComponent<AlPasar>().accion = () => cursorObjetivo = yPez;
    }

    /// <summary>Anima el cursor-pez y pinta los volúmenes.</summary>
    void ActualizarOpciones(float dt)
    {
        if (!opciones.activeSelf) return;
        cursorY = Mathf.Lerp(cursorY, cursorObjetivo, 1f - Mathf.Exp(-dt * 14f));
        float bx = Mathf.Sin(tiempo * 5f) * 4f;
        L.Poner(cursorPez, 350 + bx, cursorY - 22, 428 + bx, cursorY + 22);
        PintarSegmentos(barraMusica, sfx != null ? sfx.volumenMusica : 0.8f);
        PintarSegmentos(barraEfectos, sfx != null ? sfx.volumenEfectos : 0.6f);
        L.Set(txtPantalla, Screen.fullScreen ? "SÍ" : "NO");
    }

    void PintarSegmentos(Image[] seg, float v)
    {
        int n = Mathf.RoundToInt(v * seg.Length);
        for (int i = 0; i < seg.Length; i++)
        {
            float k = i / (float)(seg.Length - 1);
            seg[i].color = i < n ? Color.Lerp(new Color(0.35f, 0.75f, 0.2f), new Color(0.95f, 0.85f, 0.2f), k) : new Color(0.1f, 0.16f, 0.13f);
        }
    }

    /// <summary>Regresa al menú principal y detiene la partida.</summary>
    public void MostrarMenu()
    {
        Time.timeScale = 1f;
        if (gm != null) gm.DetenerJuego();
        CerrarTodoModal();
        menu.SetActive(true); opciones.SetActive(false); comoJugar.SetActive(false);
        juego.SetActive(false); fin.SetActive(false);
    }

    /// <summary>Botón JUGAR / Reintentar: arranca la partida y cuenta la historia.</summary>
    public void Jugar()
    {
        menu.SetActive(false); fin.SetActive(false); opciones.SetActive(false); comoJugar.SetActive(false);
        juego.SetActive(true);
        Time.timeScale = 1f;
        gm.IniciarJuego();
        IrA(0, true);
        AbrirModal("LA PUNTILLA, CIUDAD DEL CARMEN",
            "Diriges la cooperativa de pesca de La Puntilla.\n" +
            "Cada día sacas mojarra de la laguna, la limpias y la vendes... pero las vísceras " +
            "terminan en la calle o en el canal.\n\n¿Aguantarás 5 días cuidando a tu comunidad y a la laguna?",
            null, "¡A trabajar!", gm.AnunciarDia, null, null, true);
    }

    public void AbrirOpciones() { opciones.SetActive(true); opciones.transform.SetAsLastSibling(); cursorObjetivo = 286f; }
    public void AbrirComoJugar() { comoJugar.SetActive(true); comoJugar.transform.SetAsLastSibling(); }

    // ================================================================== JUEGO: ESTRUCTURA
    RectTransform capaSuperior;

    /// <summary>Las 3 pantallas + HUD + textos flotantes + tarjetas.</summary>
    void ConstruirJuego()
    {
        var r = NuevoLienzo("Juego", canvas.transform);
        juego = r.gameObject;
        for (int i = 0; i < 3; i++)
            pantallas[i] = L.Llenar(r, new[] { "Muelle", "Proceso", "Patio" }[i]).gameObject.AddComponent<CanvasGroup>();
        ConstruirMuelle(pantallas[0].transform);
        ConstruirProceso(pantallas[1].transform);
        ConstruirPatio(pantallas[2].transform);
        capaSuperior = L.Llenar(r, "CapaSuperior");
        ConstruirHud(capaSuperior);
        capaFlotantes = L.Llenar(capaSuperior, "Flotantes");
        ConstruirBanner(capaSuperior);
        ConstruirModal(capaSuperior);
    }

    /// <summary>Limpia el estado visual al empezar una partida nueva.</summary>
    void AlIniciar()
    {
        CerrarTodoModal();
        alfaCalle = alfaLaguna = 0f; protestaEntrada = 0f; maquinaAnim = -1f;
        dineroMostrado = -1f; barraComunidad.mostrado = barraAgua.mostrado = -1f;
    }

    // ---------------- pestañas con número y alerta "!"
    class Pestana { public Image brillo; public RectTransform alerta; public int indice; }
    readonly List<Pestana> pestanas = new List<Pestana>();

    /// <summary>Botones invisibles sobre las pestañas dibujadas, con número de paso y alerta "!".</summary>
    void Pestanas(Transform p, float[] xs, float y0, float y1)
    {
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            float x0 = xs[i * 2], x1 = xs[i * 2 + 1];
            var brillo = L.Caja(p, new Color(1f, 0.85f, 0.3f, 0f), x0 + 3, y0 + 3, x1 - 3, y1 - 3, "brillo");
            L.Boton(p, x0, y0, x1, y1, () => IrA(k), "Pestaña" + i);
            var al = L.Caja(p, new Color(0.9f, 0.15f, 0.1f), x1 - 30, y0 - 14, x1 - 2, y0 + 14, "alerta");
            al.gameObject.AddComponent<Outline>().effectColor = Color.white;
            Estirar(L.Txt(al.transform, 0, 0, L.W, L.H, "!", Color.white, TextAnchor.MiddleCenter, 0.9f), 24);
            pestanas.Add(new Pestana { brillo = brillo, alerta = al.rectTransform, indice = i });
        }
    }

    /// <summary>Hace que un texto llene a su padre con un tamaño máximo dado (en px de imagen).</summary>
    static void Estirar(Text t, float alto)
    {
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
        t.resizeTextMaxSize = Mathf.Max(8, Mathf.RoundToInt(alto * L.K));
    }

    /// <summary>¿Hay algo pendiente en cada apartado? (guía visual automática)</summary>
    bool Pendiente(int i)
    {
        switch (i)
        {
            case 0: return gm.PuedePescar && gm.MojarraCruda < 0.01f && gm.MojarraLimpia < 0.01f && gm.Visceras < 0.01f;
            case 1: return gm.MojarraCruda > 0.01f || (!gm.TieneMaquina && gm.Alcanza(gm.costoMaquina));
            default: return gm.MojarraLimpia > 0.01f || gm.Visceras > 0.01f;
        }
    }

    /// <summary>Hace parpadear las pestañas que tienen algo pendiente.</summary>
    void ActualizarPestanas()
    {
        float pulso = 0.5f + 0.5f * Mathf.Sin(tiempo * 5f);
        foreach (var p in pestanas)
        {
            bool on = Pendiente(p.indice) && p.indice != PantallaActual;
            p.brillo.color = new Color(1f, 0.85f, 0.3f, on ? 0.12f + 0.25f * pulso : 0f);
            p.alerta.gameObject.SetActive(on);
            float s = 1f + 0.18f * pulso;
            p.alerta.localScale = new Vector3(s, s, 1f);
        }
    }

    float transicion = 1f; int pantallaAnterior;
    /// <summary>Cambia de apartado (0 Muelle, 1 Proceso, 2 Patio) con transición.</summary>
    public void IrA(int i, bool inmediato = false)
    {
        if (i == PantallaActual && !inmediato) return;
        pantallaAnterior = PantallaActual;
        PantallaActual = i;
        transicion = inmediato ? 1f : 0f;
        if (!inmediato) Sfx.Sonar("pestana");
    }

    /// <summary>Desvanecido + deslizamiento entre apartados.</summary>
    void ActualizarTransicion(float dt)
    {
        transicion = Mathf.Min(1f, transicion + dt / Mathf.Max(0.01f, duracionTransicion));
        float k = L.Suave(transicion);
        for (int i = 0; i < 3; i++)
        {
            var cg = pantallas[i];
            bool act = i == PantallaActual;
            float a = act ? k : (i == pantallaAnterior ? 1f - k : 0f);
            if (transicion >= 1f) a = act ? 1f : 0f;
            cg.alpha = a;
            cg.interactable = cg.blocksRaycasts = act && transicion > 0.6f;
            var rt = (RectTransform)cg.transform;
            float dir = PantallaActual > pantallaAnterior ? 1f : -1f;
            float dx = act ? (1f - k) * 40f * dir : (i == pantallaAnterior ? -k * 40f * dir : 0f);
            rt.anchoredPosition = new Vector2(dx, 0);
            if (cg.gameObject.activeSelf != (a > 0.001f)) cg.gameObject.SetActive(a > 0.001f);
        }
    }

    // ================================================================== HUD (4 datos grandes)
    class Barra
    {
        public RectTransform fill; public Image fillImg; public Text txt; public float mostrado = -1f;
        /// <summary>Mueve la barra suavemente hacia v (0..1) y escribe su texto.</summary>
        public void Set(float v, string s, Color c, float dt)
        {
            v = Mathf.Clamp01(v);
            mostrado = mostrado < 0f ? v : Mathf.Lerp(mostrado, v, 1f - Mathf.Exp(-dt * 6f));
            fill.anchorMax = new Vector2(Mathf.Max(0.001f, mostrado), 1f);
            fillImg.color = c;
            L.Set(txt, s);
        }
    }

    /// <summary>Barra con relleno, brillo y texto centrado.</summary>
    Barra NuevaBarra(Transform p, float x0, float y0, float x1, float y1)
    {
        var bg = L.Caja(p, new Color(0.05f, 0.04f, 0.04f), x0, y0, x1, y1, "barra");
        bg.gameObject.AddComponent<Outline>().effectColor = new Color(0.6f, 0.45f, 0.25f);
        var f = new GameObject("relleno", typeof(RectTransform), typeof(Image));
        f.transform.SetParent(bg.transform, false);
        var frt = (RectTransform)f.transform;
        frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(0.5f, 1f);
        frt.offsetMin = new Vector2(3, 3); frt.offsetMax = new Vector2(-1, -3);
        var fi = f.GetComponent<Image>(); fi.raycastTarget = false;
        var br = new GameObject("brillo", typeof(RectTransform), typeof(Image));
        br.transform.SetParent(f.transform, false);
        var brt = (RectTransform)br.transform;
        brt.anchorMin = new Vector2(0, 0.6f); brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        var bi = br.GetComponent<Image>(); bi.color = new Color(1, 1, 1, 0.22f); bi.raycastTarget = false;
        var t = L.Txt(bg.transform, 0, 0, L.W, L.H, "", Color.white, TextAnchor.MiddleCenter, 0.7f);
        Estirar(t, (y1 - y0) * 0.72f);
        return new Barra { fill = frt, fillImg = fi, txt = t };
    }

    Text txtDinero, txtDia; Barra barraComunidad, barraAgua, barraDia;
    float dineroMostrado = -1f, golpeDinero; RectTransform alertaVisceras;

    /// <summary>Tira superior: Dinero, Comunidad %, Calidad del Agua %, Día (1/5).</summary>
    void ConstruirHud(Transform p)
    {
        var tira = L.Panel(p, "panel_madera.png", -10, -10, L.W + 10, 100, 1.6f);
        tira.raycastTarget = true;
        Color caja = new Color(0.1f, 0.07f, 0.05f, 0.92f);
        // Dinero
        Recuadro(p, caja, 14, 12, 330, 86);
        L.Img(p, L.S("icono_moneda.png", 0, true), 22, 22, 74, 76, "icono").preserveAspect = true;
        txtDinero = L.Txt(p, 82, 14, 324, 84, "$500", Amarillo, TextAnchor.MiddleLeft, 0.72f);
        // Comunidad
        Recuadro(p, caja, 344, 12, 688, 86);
        L.Img(p, L.S("icono_carita.png", 0, true), 352, 22, 404, 76, "icono").preserveAspect = true;
        L.Txt(p, 412, 14, 682, 42, "COMUNIDAD", Crema, TextAnchor.MiddleLeft, 0.8f);
        barraComunidad = NuevaBarra(p, 412, 46, 680, 78);
        // Agua
        Recuadro(p, caja, 702, 12, 1046, 86);
        L.Img(p, L.S("icono_gota.png", 0, true), 710, 22, 762, 76, "icono").preserveAspect = true;
        L.Txt(p, 770, 14, 1040, 42, "CALIDAD DEL AGUA", Crema, TextAnchor.MiddleLeft, 0.8f);
        barraAgua = NuevaBarra(p, 770, 46, 1038, 78);
        // Día
        Recuadro(p, caja, 1060, 12, 1362, 86);
        L.Img(p, L.S("icono_reloj.png", 0, true), 1068, 22, 1120, 76, "icono").preserveAspect = true;
        txtDia = L.Txt(p, 1126, 12, 1356, 46, "DÍA 1/5", Color.white, TextAnchor.MiddleLeft, 0.8f);
        barraDia = NuevaBarra(p, 1128, 50, 1354, 78);
        // alerta de vísceras acumuladas (visible en las 3 pantallas)
        var al = L.Caja(p, new Color(0.75f, 0.1f, 0.08f, 0.92f), 344, 106, 1032, 140, "alertaVisceras");
        al.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.85f, 0.3f);
        txtAlerta = L.Txt(al.transform, 0, 0, L.W, L.H, "", Color.white, TextAnchor.MiddleCenter, 0.6f);
        Estirar(txtAlerta, 22);
        txtAlerta.rectTransform.offsetMin = new Vector2(8, 0); txtAlerta.rectTransform.offsetMax = new Vector2(-8, 0);
        imgAlerta = al;
        alertaVisceras = al.rectTransform;
    }

    void Recuadro(Transform p, Color c, float x0, float y0, float x1, float y1)
    {
        var b = L.Caja(p, c, x0, y0, x1, y1, "recuadro");
        b.gameObject.AddComponent<Outline>().effectColor = new Color(0.85f, 0.65f, 0.3f, 0.9f);
    }

    static Color ColorNivel(float v) => v > 60 ? new Color(0.3f, 0.8f, 0.3f) : v > 30 ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.9f, 0.25f, 0.2f);

    /// <summary>Refresca el HUD (el dinero cuenta hacia el valor nuevo y brinca al cambiar).</summary>
    void ActualizarHud(float dt)
    {
        if (dineroMostrado < 0f) dineroMostrado = gm.Dinero;
        float dif = gm.Dinero - dineroMostrado;
        if (Mathf.Abs(dif) > 0.5f)
        {
            if (golpeDinero < 0.2f) golpeDinero = 1f;
            dineroMostrado += dif * (1f - Mathf.Exp(-dt * 8f));
            if (Mathf.Abs(gm.Dinero - dineroMostrado) < 1f) dineroMostrado = gm.Dinero;
        }
        golpeDinero = Mathf.MoveTowards(golpeDinero, 0f, dt * 3f);
        L.Set(txtDinero, "$" + Mathf.Round(dineroMostrado).ToString("N0"));
        float s = 1f + 0.12f * golpeDinero;
        txtDinero.rectTransform.localScale = new Vector3(s, s, 1);
        txtDinero.color = Color.Lerp(Amarillo, dif >= 0 ? colorBueno : colorMalo, golpeDinero);

        barraComunidad.Set(gm.Comunidad / 100f, $"{gm.Comunidad:0}%", ColorNivel(gm.Comunidad), dt);
        barraAgua.Set(gm.Agua / 100f, $"{gm.Agua:0}%", gm.Agua > 60 ? new Color(0.25f, 0.65f, 1f) : ColorNivel(gm.Agua), dt);
        L.Set(txtDia, $"DÍA {gm.Dia}/{gm.diasParaGanar}");
        float tr = Mathf.Max(0f, gm.TiempoDia);
        barraDia.Set(tr / gm.duracionDia, $"{(int)tr / 60}:{(int)tr % 60:00}", tr < 10f && Mathf.Repeat(tiempo, 0.6f) < 0.3f ? colorMalo : new Color(0.85f, 0.65f, 0.25f), dt);

        // Franja de aviso: vísceras con olor (rojo si son demasiadas) o "¡haz algo!" por inactividad
        string aviso = null; bool grave = false;
        if (gm.OlorActual > 0f)
        {
            grave = gm.AlertaVisceras;
            aviso = (grave ? "¡DEMASIADAS VÍSCERAS! " : "Las vísceras huelen feo: ") +
                    $"-{gm.OlorActual:0.#}% Comunidad cada {gm.intervaloAcumulacion:0} s  -  ve a 3. PATIO";
        }
        else if (gm.TiempoParaInactividad < 10f && !gm.Pescando && !gm.Procesando)
        {
            grave = true;
            bool cobra = !(gm.perdonarDineroDia1 && gm.Dia == 1);
            aviso = $"¡HAZ ALGO! En {Mathf.CeilToInt(gm.TiempoParaInactividad)} s la cooperativa parada pierde -{gm.CastigoInactividadActual:0.#}% Comunidad" + (cobra ? $" y ${gm.castigoInactividadDinero:0}" : "");
        }
        else if (gm.HayBoicot && gm.Agua < gm.umbralAguaCritica)
        {
            // las dos alertas críticas a la vez: un texto corto combinado en la misma franja
            grave = true;
            aviso = $"¡AGUA CRÍTICA ({gm.Agua:0}%) Y COMUNIDAD MOLESTA ({gm.Comunidad:0}%)! Pescas menos y te pagan {gm.penalizacionVentaBoicot * 100:0}% menos";
        }
        else if (gm.HayBoicot)
        {
            grave = true;
            aviso = $"¡COMUNIDAD MOLESTA ({gm.Comunidad:0}%)! Te pagan {gm.penalizacionVentaBoicot * 100:0}% menos  -  limpia calles en 3. PATIO";
        }
        else if (gm.Agua < gm.umbralAguaBaja)
        {
            grave = gm.Agua < gm.umbralAguaCritica;
            aviso = grave ? $"¡AGUA CRÍTICA ({gm.Agua:0}%)! Pescas {(1f - gm.kgConAguaCritica) * 100:0}% menos  -  limpia la playa en 1. MUELLE"
                          : $"Cuida la salud del agua ({gm.Agua:0}%): pescas {(1f - gm.kgConAguaBaja) * 100:0}% menos";
        }
        else if (gm.Comunidad < gm.umbralComunidadBaja)
        {
            grave = gm.Comunidad < gm.umbralProtesta + 10f;
            aviso = $"Cuida el ánimo de la comunidad ({gm.Comunidad:0}%)  -  limpia las calles en 3. PATIO";
        }
        bool al = aviso != null && !fin.activeSelf;
        alertaVisceras.gameObject.SetActive(al);
        if (al)
        {
            L.Set(txtAlerta, aviso);
            imgAlerta.color = grave ? new Color(0.75f, 0.1f, 0.08f, 0.92f) : new Color(0.45f, 0.4f, 0.08f, 0.9f);
            float k = grave ? 1f + 0.03f * Mathf.Sin(tiempo * 8f) : 1f;
            alertaVisceras.localScale = new Vector3(k, k, 1);
        }
    }
    Text txtAlerta; Image imgAlerta;

    // ================================================================== 1. EL MUELLE
    Image barcoAmarrado, barcoSaliendo, barcoRegresando, botonPescaImg, cooldownPesca;
    Button btnPescar, btnMejorar;
    Text txtPescar, txtPescarSub, txtHoy, txtMejorar, txtMejorarSub, txtCruda;
    Image fondoCruda, aguaSucia;
    Button btnPlaya; Text txtPlaya;
    RectTransform muelleRaiz;
    class Ave { public RectTransform rt, alas; public Image[] imgs; public float x, y, vel, fase, esc; }
    readonly List<Ave> aves = new List<Ave>();
    RectTransform grupoProtesta; readonly List<RectTransform> manifestantes = new List<RectTransform>();
    readonly List<float> fasesManif = new List<float>(); Text txtConsigna; CanvasGroup cgProtesta; float protestaEntrada;

    /// <summary>Muelle: botón SALIR A PESCAR, mejora de lancha, lancha animada, gaviotas.</summary>
    void ConstruirMuelle(Transform p)
    {
        muelleRaiz = (RectTransform)p;
        L.Img(p, L.S("muelle_fondo.jpg"), 0, 0, L.W, L.H, "fondo");
        // el mar se oscurece conforme baja la Calidad del Agua (máscara solo del agua)
        aguaSucia = L.Img(p, L.S("muelle_agua_sucia.png"), 0, 0, L.W, L.H, "aguaSucia");
        for (int i = 0; i < 3; i++) aves.Add(NuevaAve(p, i));
        barcoAmarrado = L.Img(p, L.S("barco_amarrado.png"), 590, 228, 1065, 478, "barcoAmarrado");
        barcoSaliendo = L.Img(p, L.S("barco_saliendo.png"), 500, 200, 745, 345, "barcoSaliendo");
        barcoRegresando = L.Img(p, L.S("barco_regresando.png"), 540, 200, 845, 385, "barcoRegresando");
        ConstruirManifestantes(p);

        // Botón grande SALIR A PESCAR (botón amarillo de Marco, mismo lugar)
        botonPescaImg = L.Img(p, L.S("boton_pesca.png"), 38, 180, 312, 257, "botonPesca");
        cooldownPesca = L.Caja(p, new Color(0.05f, 0.05f, 0.08f, 0.6f), 42, 184, 308, 253, "enfriamiento");
        txtPescar = L.Txt(p, 50, 186, 300, 232, "SALIR A PESCAR", Color.white, TextAnchor.MiddleCenter, 0.75f);
        txtPescarSub = L.Txt(p, 50, 230, 300, 252, "Gasolina", TextoOscuro, TextAnchor.MiddleCenter, 0.85f, false);
        btnPescar = L.Boton(p, 40, 182, 310, 255, () => Accion(gm.SalirAPescar, 175, 175, "motor"), "SalirAPescar");
        // Pesca de hoy (aviso de sobrepesca)
        txtHoy = L.Txt(p, 44, 264, 324, 300, "HOY: 0/50 kg", Color.white, TextAnchor.MiddleCenter, 0.72f);
        // Mejorar lancha (botón de Marco)
        txtMejorar = L.Txt(p, 50, 307, 302, 330, "MEJORAR LANCHA  $500", Color.white, TextAnchor.MiddleCenter, 0.85f);
        txtMejorarSub = L.Txt(p, 50, 328, 302, 345, "Nivel 1/3", new Color(0.6f, 1f, 0.6f), TextAnchor.MiddleCenter, 0.9f);
        btnMejorar = L.Boton(p, 40, 305, 312, 347, () => Accion(gm.MejorarLancha, 175, 300, "mejora"), "MejorarLancha");
        // Pista: mojarra por limpiar
        fondoCruda = L.Caja(p, new Color(0.08f, 0.06f, 0.05f, 0.85f), 22, 376, 334, 408, "pista");
        txtCruda = L.Txt(fondoCruda.transform, 0, 0, L.W, L.H, "", Amarillo, TextAnchor.MiddleCenter, 0.6f);
        Estirar(txtCruda, 20);
        // Limpiar playa: recupera agua, 1 vez por día y con espera
        btnPlaya = L.BotonPixel(p, "boton_azul.png", "", 22, 416, 334, 476, () => Accion(gm.LimpiarPlaya, 178, 410, "playa"));
        txtPlaya = btnPlaya.GetComponentInChildren<Text>();
        txtPlaya.resizeTextMaxSize = Mathf.RoundToInt(20 * L.K);

        Pestanas(p, new float[] { 0, 455, 460, 912, 918, 1376 }, 708, 768);
    }

    /// <summary>Gaviota con alas que aletean (dos piezas).</summary>
    Ave NuevaAve(Transform p, int i)
    {
        var a = new Ave { x = Random.Range(400f, L.W), y = 130 + i * 30 + Random.Range(0, 20), vel = Random.Range(28f, 45f), fase = Random.value * 6f, esc = Random.Range(0.32f, 0.45f) };
        a.rt = L.Zona(p, 0, 0, 10, 10, "gaviota");
        var alas = L.Img(a.rt, L.S("../gaviota_alas.png"), 0, 0, L.W, L.H, "alas");
        a.alas = alas.rectTransform;
        a.alas.pivot = new Vector2(0.5f, 1f - 30f / 52f);
        var cuerpo = L.Img(a.rt, L.S("../gaviota_cuerpo.png"), 0, 0, L.W, L.H, "cuerpo");
        a.imgs = new[] { alas, cuerpo };
        return a;
    }

    /// <summary>Manifestantes recortados de la imagen, aparecen cuando la Comunidad está muy baja.</summary>
    void ConstruirManifestantes(Transform p)
    {
        grupoProtesta = L.Llenar(p, "Protesta");
        cgProtesta = grupoProtesta.gameObject.AddComponent<CanvasGroup>();
        cgProtesta.blocksRaycasts = false;
        cgProtesta.alpha = 0f;
        var spr = L.S("manifestantes.png", 0, true);
        if (spr == null) return;
        var tex = spr.texture;
        float[] cortes = { 92, 305, 513, 645, 858, 991, 1204, 1313, 1555, 1659, 1912, 2085 };
        float X0 = 360, Y0 = 430, ANCHO = 620, ALTO = 310;
        for (int i = 0; i < cortes.Length - 1; i++)
        {
            float a = cortes[i], b = cortes[i + 1];
            var s = Sprite.Create(tex, new Rect(a, 0, b - a, tex.height), new Vector2(0.5f, 0f), 100f);
            var img = L.Img(grupoProtesta, s, X0 + a / tex.width * ANCHO, Y0, X0 + b / tex.width * ANCHO, Y0 + ALTO, "persona" + i);
            manifestantes.Add(img.rectTransform);
            fasesManif.Add(Random.value * 6f);
        }
        txtConsigna = L.Txt(grupoProtesta, 380, 404, 980, 440, "", Amarillo, TextAnchor.MiddleCenter, 0.8f);
    }

    /// <summary>Anima la lancha según el progreso del viaje y refresca los botones del muelle.</summary>
    void ActualizarMuelle(float dt)
    {
        if (!pantallas[0].gameObject.activeSelf) return;
        float t = tiempo;

        // ----- lancha: sale (0–40%), pesca lejos (40–60%) y regresa (60–100%)
        float bob = Mathf.Sin(t * 1.7f) * 2.2f, rot = Mathf.Sin(t * 1.1f) * 0.7f;
        Vector2 muelle = new Vector2(827.5f, 353f), lejos = new Vector2(505f, 238f);
        SetBarco(barcoAmarrado, 0f, 0, 0, 0, 0); SetBarco(barcoSaliendo, 0f, 0, 0, 0, 0); SetBarco(barcoRegresando, 0f, 0, 0, 0, 0);
        float pv = gm.ProgresoViaje;
        if (!gm.Pescando) SetBarco(barcoAmarrado, 1f, muelle.x, muelle.y + bob, 475, rot);
        else if (pv < 0.4f)
        {
            float q = pv / 0.4f; Vector2 pos; float esc; Vector2 medio = new Vector2(622.5f, 272.5f);
            if (q < 0.4f) { float k = L.Suave(q / 0.4f); pos = Vector2.Lerp(new Vector2(790, 345), medio, k); esc = Mathf.Lerp(1.85f, 1f, k); }
            else { float k = L.Suave((q - 0.4f) / 0.6f); pos = Vector2.Lerp(medio, lejos, k); esc = Mathf.Lerp(1f, 0.24f, k); }
            float fa = Mathf.Clamp01(q / 0.15f);
            SetBarco(barcoAmarrado, 1f - fa, muelle.x - q * 60f, muelle.y + bob, 475, rot);
            SetBarco(barcoSaliendo, fa, pos.x, pos.y + bob * esc, 245 * esc, rot);
            if (Random.value < dt * 30f) Espuma(pos + new Vector2(105 * esc, 55 * esc), esc);
        }
        else if (pv < 0.6f) SetBarco(barcoSaliendo, 1f, lejos.x + Mathf.Sin(t * 0.8f) * 10f, lejos.y + bob * 0.3f, 245 * 0.24f, rot * 2f);
        else
        {
            float q = (pv - 0.6f) / 0.4f; Vector2 pos; float esc; Vector2 medio = new Vector2(692.5f, 292.5f);
            if (q < 0.6f) { float k = L.Suave(q / 0.6f); pos = Vector2.Lerp(lejos, medio, k); esc = Mathf.Lerp(0.24f, 1f, k); }
            else { float k = L.Suave((q - 0.6f) / 0.4f); pos = Vector2.Lerp(medio, new Vector2(812, 345), k); esc = Mathf.Lerp(1f, 1.5f, k); }
            float fa = Mathf.Clamp01((q - 0.85f) / 0.15f);
            SetBarco(barcoRegresando, 1f - fa, pos.x, pos.y + bob * esc, 305 * esc, rot);
            SetBarco(barcoAmarrado, fa, muelle.x, muelle.y + bob, 475, rot);
            if (Random.value < dt * 30f) Espuma(pos + new Vector2(-140 * esc, 75 * esc), esc);
        }

        // ----- botón SALIR A PESCAR con enfriamiento visual
        btnPescar.interactable = gm.PuedePescar;
        cooldownPesca.gameObject.SetActive(gm.Pescando || !gm.PuedePescar);
        float resto = gm.Pescando ? 1f - pv : 1f;
        L.Poner(cooldownPesca.rectTransform, 42, 184, 42 + 266 * resto, 253);
        if (gm.Pescando)
        {
            L.Set(txtPescar, "PESCANDO...");
            L.Set(txtPescarSub, $"Regresa en {(1f - pv) * gm.DuracionViajeActual:0.0} s");
        }
        else
        {
            L.Set(txtPescar, "SALIR A PESCAR");
            L.Set(txtPescarSub, gm.PuedePescar ? $"Gasolina -${gm.costoViaje:0}  ·  -{gm.AguaPorViajeActual:0.#}% Agua" : $"Necesitas ${gm.costoViaje:0} de gasolina");
        }
        float lat = gm.PuedePescar ? 1f + Mathf.Sin(t * 4f) * 0.02f : 1f;
        botonPescaImg.rectTransform.localScale = txtPescar.rectTransform.localScale = new Vector3(lat, lat, 1f);

        // ----- pesca de hoy
        float hoy = gm.PescaHoy;
        L.Set(txtHoy, $"HOY: {hoy:0}/{gm.limiteSobrepesca:0} kg  ·  Peces: {(1f - gm.Agotamiento) * 100:0}%" + (gm.PescaInvasivaHoy ? " (lenta)" : ""));
        txtHoy.color = hoy >= gm.limiteSobrepesca ? colorMalo : hoy >= gm.limiteSobrepesca * 0.7f ? Amarillo : Color.white;

        // ----- mejorar lancha
        bool max = gm.NivelLancha >= gm.nivelMaxLancha;
        L.Set(txtMejorar, max ? "LANCHA AL MÁXIMO" : $"MEJORAR LANCHA  ${gm.costoMejoraLancha:0}");
        float multSig = max ? 0 : gm.kgPorNivel[Mathf.Clamp(gm.NivelLancha, 0, gm.kgPorNivel.Length - 1)];
        L.Set(txtMejorarSub, max ? $"Nivel {gm.NivelLancha}/{gm.nivelMaxLancha}" : $"Nv {gm.NivelLancha}/{gm.nivelMaxLancha}: kilos x{multSig:0.#}, contamina {gm.aguaPorViaje[Mathf.Clamp(gm.NivelLancha, 0, gm.aguaPorViaje.Length - 1)]:0.#}% Agua");
        btnMejorar.interactable = !max && gm.Alcanza(gm.costoMejoraLancha);
        txtMejorar.color = btnMejorar.interactable ? Color.white : new Color(0.7f, 0.7f, 0.7f);

        // ----- pista
        fondoCruda.gameObject.SetActive(gm.MojarraCruda > 0.01f);
        L.Set(txtCruda, $"{gm.MojarraCruda:0} kg de mojarra por limpiar  -  ve a 2. PROCESO");

        // ----- limpiar playa
        btnPlaya.interactable = gm.PlayaDisponible && gm.Alcanza(gm.costoLimpiarPlaya);
        L.Set(txtPlaya, gm.PlayaUsadaHoy
            ? (gm.RecargaPlaya > 0f ? $"PLAYA LIMPIA  (espera {Mathf.CeilToInt(gm.RecargaPlaya)} s)\nMañana puedes otra vez" : "PLAYA LIMPIA\nMañana puedes otra vez")
            : $"LIMPIAR PLAYA  ${gm.costoLimpiarPlaya:0}\n+{gm.aguaLimpiarPlaya:0}% Agua  (1 vez al día)");

        // ----- el mar se ve más oscuro mientras más sucia está el agua
        aguaSucia.color = new Color(1, 1, 1, Mathf.Clamp01((100f - gm.Agua) / 85f) * 0.9f);

        // ----- gaviotas (no pasan sobre el panel)
        foreach (var a in aves)
        {
            a.x += a.vel * dt;
            if (a.x > L.W + 80) { a.x = -80; a.y = 125 + Random.Range(0, 90); }
            L.Centro(a.rt, a.x, a.y + Mathf.Sin(t * 0.9f + a.fase) * 8f, 110 * a.esc, 52 * a.esc);
            a.alas.localScale = new Vector3(1f, Mathf.Cos(t * 7f + a.fase), 1f);
            float al = Mathf.Clamp01((a.x - 360f) / 60f);
            foreach (var im in a.imgs) im.color = new Color(1, 1, 1, al);
        }

        // ----- manifestantes cuando la Comunidad está muy baja
        bool prot = gm.Comunidad < gm.umbralProtesta + 15f;
        protestaEntrada = Mathf.MoveTowards(protestaEntrada, prot ? 1f : 0f, dt * 0.8f);
        cgProtesta.alpha = Mathf.Clamp01(protestaEntrada * 3f);
        grupoProtesta.anchoredPosition = new Vector2((1f - L.Suave(protestaEntrada)) * -700f * L.K, 0);
        for (int i = 0; i < manifestantes.Count; i++)
        {
            manifestantes[i].anchoredPosition = new Vector2(0, Mathf.Abs(Mathf.Sin(t * 5f + fasesManif[i])) * 10f * L.K);
            manifestantes[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 3f + fasesManif[i]) * 2f);
        }
        if (txtConsigna != null)
        {
            string[] c = { "¡QUEREMOS UNA CALLE LIMPIA!", "¡NO MÁS VÍSCERAS!", "¡FUERA LA BASURA!" };
            L.Set(txtConsigna, c[(int)(t / 2.2f) % c.Length]);
            float sc = 1f + Mathf.Abs(Mathf.Sin(t * 5f)) * 0.06f;
            txtConsigna.rectTransform.localScale = new Vector3(sc, sc, 1f);
        }
    }

    /// <summary>Coloca una de las 3 imágenes de la lancha (centro, ancho, giro, transparencia).</summary>
    void SetBarco(Image img, float alfa, float cx, float cy, float ancho, float rot)
    {
        bool vis = alfa > 0.01f;
        if (img.gameObject.activeSelf != vis) img.gameObject.SetActive(vis);
        if (!vis) return;
        var s = img.sprite;
        float alto = s != null ? ancho * s.rect.height / s.rect.width : ancho * 0.5f;
        L.Centro(img.rectTransform, cx, cy, ancho, alto);
        img.rectTransform.localRotation = Quaternion.Euler(0, 0, rot);
        img.color = new Color(1, 1, 1, alfa);
    }

    // ================================================================== 2. PROCESO
    CanvasGroup varianteCon; Image destello, ledMaquina, fondoMesa, progresoFill;
    Text txtPorLimpiarSin, txtAyudantesSin, txtLimpiaSin, txtViscSin, txtLineaCon, txtLimpiaCon, txtViscCon, txtMesa;
    Text txtAyudSin, txtAyudCon, txtDesv, txtDesvSub, txtComprar, txtComprarPrecio;
    Button btnAyudSin, btnAyudCon, btnComprar, btnDesv;
    readonly List<Text> olores = new List<Text>();
    RectTransform capaParticulasProceso;
    float timerPez, maquinaAnim = -1f;
    Button btnMejMaq; Text txtMejMaq, txtAyudSinSub;

    /// <summary>Proceso: imagen sin máquina / con máquina, botón DESVISCERAR, ayudantes, compra de máquina.</summary>
    void ConstruirProceso(Transform p)
    {
        // --- variante SIN máquina
        var sin = L.Llenar(p, "SinMaquina");
        L.Img(sin, L.S("proceso_sin.jpg"), 0, 0, L.W, L.H, "fondo");
        txtPorLimpiarSin = L.Txt(sin, 52, 254, 322, 288, "POR LIMPIAR: 0 kg", Color.white, TextAnchor.MiddleCenter, 0.7f);
        txtAyudantesSin = L.Txt(sin, 52, 288, 322, 318, "AYUDANTES: 0/3", Crema, TextAnchor.MiddleCenter, 0.7f);
        txtAyudSin = L.Txt(sin, 64, 334, 308, 358, "CONTRATAR AYUDANTE  $300", new Color(1f, 0.75f, 0.35f), TextAnchor.MiddleCenter, 0.85f);
        txtAyudSinSub = L.Txt(sin, 64, 356, 308, 374, "", Crema, TextAnchor.MiddleCenter, 0.9f);
        btnAyudSin = L.Boton(sin, 57, 330, 315, 376, () => Accion(gm.ContratarAyudante, 186, 330, "mejora"), "ContratarAyudante");
        txtLimpiaSin = L.Txt(sin, 265, 414, 336, 446, "0 kg", Crema, TextAnchor.MiddleLeft, 0.72f);
        txtViscSin = L.Txt(sin, 203, 455, 330, 488, "0 kg", Crema, TextAnchor.MiddleLeft, 0.72f);
        txtComprar = L.Txt(sin, 60, 534, 310, 590, "COMPRAR MÁQUINA\nDE COMPOSTA", Color.white, TextAnchor.MiddleCenter, 0.45f);
        txtComprarPrecio = L.Txt(sin, 60, 588, 310, 620, "$1,000", Amarillo, TextAnchor.MiddleCenter, 0.8f);
        btnComprar = L.Boton(sin, 50, 525, 320, 628, () => Accion(gm.ComprarMaquina, 185, 520), "ComprarMaquina");
        Pestanas(sin, new float[] { 295, 550, 565, 812, 825, 1085 }, 706, 766);

        // --- variante CON máquina (aparece al comprarla)
        var con = L.Llenar(p, "ConMaquina");
        varianteCon = con.gameObject.AddComponent<CanvasGroup>();
        L.Img(con, L.S("proceso_con.jpg"), 0, 0, L.W, L.H, "fondo");
        txtLineaCon = L.Txt(con, 1032, 522, 1340, 552, "", Color.white, TextAnchor.MiddleLeft, 0.62f);
        txtAyudCon = L.Txt(con, 1084, 554, 1296, 588, "CONTRATAR AYUDANTE  $300", TextoOscuro, TextAnchor.MiddleCenter, 0.6f, false);
        btnAyudCon = L.Boton(con, 1077, 552, 1302, 589, () => Accion(gm.ContratarAyudante, 1190, 540, "mejora"), "ContratarAyudante");
        txtLimpiaCon = L.Txt(con, 1230, 598, 1338, 628, "0 kg", Color.white, TextAnchor.MiddleRight, 0.74f);
        L.Txt(con, 1032, 624, 1200, 652, "VÍSCERAS:", Color.white, TextAnchor.MiddleLeft, 0.7f);
        txtViscCon = L.Txt(con, 1230, 624, 1338, 652, "0 kg", Color.white, TextAnchor.MiddleRight, 0.74f);
        ledMaquina = L.Img(con, Art.Brillo(), 1296, 650, 1340, 690, "led");
        // Mejorar máquina de composta (nivel 1 -> 2 -> 3: espera 45 -> 30 -> 15 s)
        btnMejMaq = L.BotonPixel(con, "boton_amarillo.png", "", 24, 600, 340, 664, () => Accion(gm.MejorarMaquina, 182, 590, "mejora"), TextoOscuro);
        txtMejMaq = btnMejMaq.GetComponentInChildren<Text>();
        txtMejMaq.resizeTextMaxSize = Mathf.RoundToInt(20 * L.K);
        txtMejMaq.GetComponent<Outline>().enabled = false;
        Pestanas(con, new float[] { 330, 565, 573, 800, 808, 1050 }, 710, 768);

        // --- comunes: botón grande DESVISCERAR, etiqueta de la mesa, olor, partículas
        fondoMesa = L.Caja(p, new Color(0.08f, 0.08f, 0.1f, 0.85f), 690, 196, 934, 228, "mesa");
        txtMesa = L.Txt(fondoMesa.transform, 0, 0, L.W, L.H, "", new Color(0.8f, 0.95f, 1f), TextAnchor.MiddleCenter, 0.6f);
        Estirar(txtMesa, 20);
        for (int i = 0; i < 4; i++)
            olores.Add(L.Txt(p, 500, 380, 620, 430, "~", new Color(0.55f, 0.85f, 0.25f, 0f), TextAnchor.MiddleCenter, 1f, false));
        capaParticulasProceso = L.Llenar(p, "particulas");
        btnDesv = L.BotonPixel(p, "boton_verde.png", "", 548, 600, 892, 700, () => Accion(gm.Desviscerar, 720, 590, "corte"));
        txtDesv = L.Txt(btnDesv.transform, 0, 0, L.W, L.H, "DESVISCERAR MOJARRA", Color.white, TextAnchor.MiddleCenter, 0.5f);
        var rd = txtDesv.rectTransform; rd.anchorMin = new Vector2(0.04f, 0.5f); rd.anchorMax = new Vector2(0.96f, 0.92f); rd.offsetMin = rd.offsetMax = Vector2.zero;
        txtDesv.resizeTextMaxSize = Mathf.RoundToInt(30 * L.K);
        txtDesvSub = L.Txt(btnDesv.transform, 0, 0, L.W, L.H, "", new Color(0.92f, 1f, 0.85f), TextAnchor.MiddleCenter, 0.5f);
        var rs = txtDesvSub.rectTransform; rs.anchorMin = new Vector2(0.04f, 0.26f); rs.anchorMax = new Vector2(0.96f, 0.5f); rs.offsetMin = rs.offsetMax = Vector2.zero;
        txtDesvSub.resizeTextMaxSize = Mathf.RoundToInt(17 * L.K);
        var pb = L.Caja(btnDesv.transform, new Color(0.05f, 0.1f, 0.05f, 0.9f), 0, 0, 10, 10, "progreso");
        pb.rectTransform.anchorMin = new Vector2(0.06f, 0.1f); pb.rectTransform.anchorMax = new Vector2(0.94f, 0.22f); pb.rectTransform.offsetMin = pb.rectTransform.offsetMax = Vector2.zero;
        progresoFill = L.Caja(pb.transform, new Color(1f, 0.85f, 0.3f), 0, 0, 10, 10, "relleno");
        progresoFill.rectTransform.anchorMin = Vector2.zero; progresoFill.rectTransform.anchorMax = new Vector2(0f, 1f); progresoFill.rectTransform.offsetMin = progresoFill.rectTransform.offsetMax = Vector2.zero;
        destello = L.Caja(p, new Color(1, 1, 1, 0), 0, 0, L.W, L.H, "destello");
    }

    /// <summary>Refresca textos y botones del proceso; anima la máquina, los pescados y el olor.</summary>
    void ActualizarProceso(float dt)
    {
        bool con = gm.TieneMaquina;
        if (maquinaAnim >= 0f)
        {
            maquinaAnim += dt;
            varianteCon.alpha = Mathf.Clamp01(maquinaAnim / 1.2f);
            destello.color = new Color(1, 1, 1, Mathf.Clamp01(0.8f - maquinaAnim * 0.9f));
            if (maquinaAnim > 1.3f) maquinaAnim = -1f;
        }
        else { varianteCon.alpha = con ? 1f : 0f; destello.color = new Color(1, 1, 1, 0); }
        varianteCon.blocksRaycasts = varianteCon.interactable = con;
        if (!pantallas[1].gameObject.activeSelf) return;

        L.Set(txtPorLimpiarSin, $"POR LIMPIAR: {gm.MojarraCruda:0} kg");
        L.Set(txtAyudantesSin, $"DESVISCERADORES: {gm.Ayudantes}/{gm.MaxAyudantes}" + (gm.Ayudantes > 0 ? " (auto)" : ""));
        L.Set(txtLineaCon, $"POR LIMPIAR: {gm.MojarraCruda:0} kg  ·  DESVISC. {gm.Ayudantes}/{gm.MaxAyudantes}");
        L.Set(txtLimpiaSin, $"{gm.MojarraLimpia:0} kg"); L.Set(txtLimpiaCon, $"{gm.MojarraLimpia:0} kg");
        L.Set(txtViscSin, $"{gm.Visceras:0} kg"); L.Set(txtViscCon, $"{gm.Visceras:0} kg");
        txtViscSin.color = gm.AlertaVisceras ? colorMalo : Crema;
        txtViscCon.color = gm.AlertaVisceras ? colorMalo : Color.white;

        bool maxAy = gm.Ayudantes >= gm.MaxAyudantes;
        float cAy = gm.CostoAyudanteSiguiente;
        string ta = maxAy ? "DESVISCERADORES COMPLETOS" : $"CONTRATAR DESVISCERADOR  ${cAy:N0}";
        L.Set(txtAyudSin, ta); L.Set(txtAyudCon, maxAy ? "COMPLETOS" : $"+1 DESVISCERADOR  ${cAy:N0}");
        L.Set(txtAyudSinSub, maxAy ? $"Vísceras: {(1f - gm.RendimientoActual) * 100:0.#}%" : $"auto, más rápido y -{gm.reduccionViscerasPorAyudante * 100:0.#}% vísceras");
        btnAyudSin.interactable = btnAyudCon.interactable = !maxAy && gm.Alcanza(cAy);
        btnComprar.interactable = !con && gm.Alcanza(gm.costoMaquina);
        bool alcanza = gm.Alcanza(gm.costoMaquina);
        L.Set(txtComprarPrecio, alcanza ? $"${gm.costoMaquina:N0}  ¡ya te alcanza!" : $"${gm.costoMaquina:N0} (necesitas más de eso)");

        // mejorar máquina (solo con máquina)
        bool maxMaq = gm.NivelMaquina >= gm.NivelMaxMaquina;
        float cMaq = gm.CostoMejoraMaquinaSiguiente;
        btnMejMaq.interactable = con && !maxMaq && gm.Alcanza(cMaq);
        L.Set(txtMejMaq, maxMaq ? $"MÁQUINA NIVEL {gm.NivelMaquina} (MÁXIMO)\nEspera {gm.EsperaMaquinaActual:0} s entre tandas"
            : $"MEJORAR MÁQUINA  ${cMaq:N0}\nNv {gm.NivelMaquina}: espera {gm.EsperaMaquinaActual:0} s  ->  {gm.esperaMaquinaPorNivel[Mathf.Min(gm.NivelMaquina, gm.esperaMaquinaPorNivel.Length - 1)]:0} s");
        txtComprarPrecio.color = alcanza ? new Color(0.6f, 1f, 0.6f) : Amarillo;
        ledMaquina.color = gm.MaquinaLista ? new Color(0.4f, 1f, 0.4f, 0.35f + 0.45f * Mathf.Abs(Mathf.Sin(tiempo * 3f))) : new Color(1f, 0.6f, 0.1f, 0.35f + 0.45f * Mathf.Abs(Mathf.Sin(tiempo * 8f)));

        // botón grande
        btnDesv.interactable = gm.PuedeDesviscerar;
        L.Set(txtDesv, gm.Procesando ? "DESVISCERANDO..." : "DESVISCERAR MOJARRA");
        L.Set(txtDesvSub, gm.MojarraCruda > 0.01f || gm.Procesando
            ? $"{gm.MojarraCruda:0} kg  =  {gm.RendimientoActual * 100:0.#}% limpia + {(1 - gm.RendimientoActual) * 100:0.#}% vísceras"
            : "No hay mojarra: ve a 1. MUELLE");
        progresoFill.rectTransform.anchorMax = new Vector2(gm.Procesando ? gm.ProgresoProceso : 0f, 1f);
        float lat = gm.PuedeDesviscerar ? 1f + Mathf.Sin(tiempo * 4f) * 0.02f : 1f;
        btnDesv.transform.localScale = new Vector3(lat, lat, 1f);

        bool mesa = gm.MojarraCruda > 0.5f;
        fondoMesa.gameObject.SetActive(mesa);
        L.Set(txtMesa, $"EN LA MESA: {gm.MojarraCruda:0} kg");

        // pescados volando de la mesa a las cajas mientras se desviscera
        if (gm.Procesando && Time.timeScale > 0f)
        {
            timerPez -= dt;
            if (timerPez <= 0f)
            {
                timerPez = 0.18f;
                bool visc = Random.value < 0.3f;
                Vector2 desde = new Vector2(Random.Range(700, 880), Random.Range(400, 450));
                Vector2 hasta = visc ? (con ? new Vector2(430, 380) : new Vector2(550, 470)) : new Vector2(Random.value < 0.5f ? 815 : 925, 570);
                Volador(capaParticulasProceso, visc ? "icono_visceras.png" : "icono_pez.png", desde, hasta, 0.8f);
                Sfx.Sonar("corte");
            }
        }

        // olor de vísceras
        float fuerza = gm.Visceras > 0.05f ? Mathf.Clamp01(0.2f + gm.Visceras / gm.limiteVisceras * 0.8f) : 0f;
        for (int i = 0; i < olores.Count; i++)
        {
            float f = Mathf.Repeat(tiempo * 0.5f + i / (float)olores.Count, 1f);
            float x = (con ? 470 : 550) + i * 18 - 27 + Mathf.Sin(tiempo * 3f + i) * 8f;
            float y = (con ? 330 : 430) - f * 70f;
            L.Centro(olores[i].rectTransform, x, y, 40, 50);
            olores[i].color = new Color(0.55f, 0.85f, 0.25f, fuerza * Mathf.Sin(f * Mathf.PI));
        }
    }

    // ================================================================== 3. PATIO Y VENTAS
    Image capaCalle, capaLaguna, capaCamion, veloComposta;
    Button btnCalle, btnCanal, btnComposta, btnVender;
    Text bdgCalle, bdgCanal, bdgComposta, bdgVender, txtPistaPatio;
    Button btnCalles; Text txtCalles;
    readonly List<RectTransform> moscas = new List<RectTransform>();
    float alfaCalle, alfaLaguna, saltoCamion;

    /// <summary>Patio: los 4 botones de Marco con su efecto escrito, camiones y suciedad.</summary>
    void ConstruirPatio(Transform p)
    {
        L.Img(p, L.S("patio_base.jpg"), 0, 0, L.W, L.H, "fondo");
        capaCalle = L.Img(p, L.S("patio_calle.png"), 0, 0, L.W, L.H, "calleSucia");
        capaLaguna = L.Img(p, L.S("patio_laguna.png"), 0, 0, L.W, L.H, "lagunaSucia");
        capaCamion = L.Img(p, L.S("patio_camion.png"), 0, 0, L.W, L.H, "camiones");
        for (int i = 0; i < 7; i++) moscas.Add((RectTransform)L.Caja(p, new Color(0.05f, 0.05f, 0.05f, 0.9f), 0, 0, 4, 4, "mosca").transform);

        L.Img(p, L.S("patio_panel.png"), 495, 495, 882, 694, "panelBotones");
        // (primero los botones y encima los textos, para que el oscurecido de "desactivado" no los tape)
        btnCalle = L.Boton(p, 517, 517, 680, 590, () => Accion(gm.TirarCalle, 600, 505, "calle"), "TirarCalle");
        btnCanal = L.Boton(p, 695, 517, 860, 590, () => Accion(gm.TirarCanal, 778, 505, "canal"), "TirarCanal");
        btnComposta = L.Boton(p, 517, 602, 680, 675, () => { Accion(gm.VenderComposta, 600, 590); saltoCamion = 1f; }, "VenderComposta");
        btnVender = L.Boton(p, 695, 602, 860, 675, () => { Accion(gm.VenderMojarra, 778, 590); saltoCamion = 1f; }, "VenderMojarra");
        efCalle = Etiqueta(p, 566, 519, 680, 589, "TIRAR A LA CALLE", $"Gratis\n-{gm.castigoCalle:0}% Comunidad", colorMalo);
        efCanal = Etiqueta(p, 742, 519, 860, 589, "TIRAR AL CANAL", $"Gratis\n-{gm.castigoCanal:0}% Agua", colorMalo);
        Etiqueta(p, 566, 605, 680, 673, "VENDER COMPOSTA", $"${gm.precioComposta:0} por kg\nmáx {GameManager.LIMITE_DIARIO_COMPOSTA_KG:0} kg por día", colorBueno);
        Etiqueta(p, 742, 605, 860, 673, "VENDER MOJARRA", $"${gm.precioMojarra:0} por kg", colorBueno);
        // candado de la composta
        veloComposta = L.Caja(p, new Color(0.05f, 0.05f, 0.05f, 0.8f), 517, 602, 680, 675, "candado");
        Estirar(L.Txt(veloComposta.transform, 0, 0, L.W, L.H, "BLOQUEADO\nCompra la máquina\nen 2. PROCESO", Amarillo, TextAnchor.MiddleCenter, 0.3f), 22);
        bdgCalle = Insignia(p, 628, 497); bdgCanal = Insignia(p, 806, 497); bdgComposta = Insignia(p, 628, 583); bdgVender = Insignia(p, 806, 583);
        var pista = L.Caja(p, new Color(0.08f, 0.06f, 0.05f, 0.85f), 470, 458, 906, 492, "pista");
        txtPistaPatio = L.Txt(pista.transform, 0, 0, L.W, L.H, "", Amarillo, TextAnchor.MiddleCenter, 0.6f);
        Estirar(txtPistaPatio, 22);
        // Limpiar calles: sube la Comunidad y quita la basura, con espera
        btnCalles = L.BotonPixel(p, "boton_verde.png", "", 40, 600, 340, 664, () => Accion(gm.LimpiarCalles, 190, 590, "calles"));
        txtCalles = btnCalles.GetComponentInChildren<Text>();
        txtCalles.resizeTextMaxSize = Mathf.RoundToInt(20 * L.K);
        L.Img(p, L.S("patio_pestanas.png"), 343, 706, 1034, 768, "pestanas");
        Pestanas(p, new float[] { 345, 572, 578, 800, 805, 1030 }, 710, 766);
    }

    /// <summary>Título blanco + efecto en color sobre un botón dibujado.</summary>
    Text efCalle, efCanal;
    Text Etiqueta(Transform p, float x0, float y0, float x1, float y1, string titulo, string efecto, Color colEfecto)
    {
        float m = y0 + (y1 - y0) * 0.4f;
        L.Txt(p, x0, y0 + 2, x1, m, titulo, Color.white, TextAnchor.MiddleCenter, 0.62f);
        return L.Txt(p, x0, m, x1, y1 - 2, efecto, colEfecto, TextAnchor.MiddleCenter, 0.48f);
    }

    /// <summary>Pequeña etiqueta con los kilos disponibles para cada botón.</summary>
    Text Insignia(Transform p, float x, float y)
    {
        var c = L.Caja(p, new Color(0.1f, 0.08f, 0.07f, 0.92f), x - 4, y - 2, x + 54, y + 20, "insignia");
        c.gameObject.AddComponent<Outline>().effectColor = new Color(0.95f, 0.8f, 0.4f, 0.9f);
        var t = L.Txt(c.transform, 0, 0, L.W, L.H, "0 kg", Color.white, TextAnchor.MiddleCenter, 0.7f, false);
        Estirar(t, 16);
        return t;
    }

    /// <summary>Refresca botones del patio y anima camiones, suciedad y moscas.</summary>
    void ActualizarPatio(float dt)
    {
        if (!pantallas[2].gameObject.activeSelf) return;
        saltoCamion = Mathf.MoveTowards(saltoCamion, 0f, dt * 2.5f);
        float vib = Mathf.Sin(tiempo * 40f) * 0.5f + Mathf.Sin(saltoCamion * Mathf.PI * 3f) * saltoCamion * 8f;
        capaCamion.rectTransform.anchoredPosition = new Vector2(0, vib * L.K);

        float objCalle = gm.BasuraCalle <= 0 ? 0f : Mathf.Min(1f, 0.35f + gm.BasuraCalle * 0.25f);
        float objLaguna = Mathf.Clamp01((90f - gm.Agua) / 50f);
        alfaCalle = Mathf.MoveTowards(alfaCalle, objCalle, dt * 0.7f);
        alfaLaguna = Mathf.MoveTowards(alfaLaguna, objLaguna, dt * 0.5f);
        capaCalle.color = new Color(1, 1, 1, alfaCalle);
        capaLaguna.color = new Color(1, 1, 1, alfaLaguna);
        for (int i = 0; i < moscas.Count; i++)
        {
            float a = tiempo * (2.5f + i * 0.3f) + i * 1.7f;
            L.Centro(moscas[i], 230 + Mathf.Cos(a) * (50 + i * 6), 360 + Mathf.Sin(a * 1.3f) * 30, 4, 4);
            moscas[i].gameObject.SetActive(alfaCalle > 0.3f);
        }

        bool hayV = gm.Visceras > 0.01f;
        btnCalle.interactable = btnCanal.interactable = hayV;
        btnComposta.interactable = gm.MaquinaLista && hayV;
        btnVender.interactable = gm.MojarraLimpia > 0.01f;
        btnCalles.interactable = !gm.LimpioCallesHoy && gm.RecargaCalles <= 0f && gm.Alcanza(gm.costoLimpiarCalles);
        L.Set(txtCalles, gm.LimpioCallesHoy ? (gm.RecargaCalles > 0f ? $"CALLES LIMPIAS  (espera {Mathf.CeilToInt(gm.RecargaCalles)} s)\nMañana puedes otra vez" : "CALLES LIMPIAS\nMañana puedes otra vez") : gm.RecargaCalles > 0f ? $"CALLES LIMPIAS\nEspera {Mathf.CeilToInt(gm.RecargaCalles)} s" : $"LIMPIAR CALLES  ${gm.costoLimpiarCalles:0}\n+{gm.comunidadLimpiarCalles:0}% Comunidad");
        veloComposta.gameObject.SetActive(!gm.TieneMaquina);
        L.Set(bdgCalle, $"{gm.Visceras:0} kg"); L.Set(bdgCanal, $"{gm.Visceras:0} kg");
        L.Set(bdgComposta, !gm.TieneMaquina ? "-" : gm.CupoCompostaHoy <= 0.01f ? "TOPE HOY" : gm.MaquinaLista ? "LISTA" : $"{Mathf.CeilToInt(gm.RecargaMaquinaRestante)} s"); bdgComposta.color = gm.MaquinaLista ? colorBueno : Amarillo; L.Set(bdgVender, $"{gm.MojarraLimpia:0} kg");
        string pista = gm.AlertaVisceras ? "¡Las vísceras apestan! Decide qué hacer con ellas"
            : hayV ? "¿Qué haces con las vísceras?"
            : gm.MojarraLimpia > 0.01f ? "Vende tu mojarra limpia al camión"
            : "Nada que vender: ve a 1. MUELLE";
        L.Set(txtPistaPatio, pista);
        // el castigo depende de los kilos: se muestra el número exacto antes de presionar
        L.Set(efCalle, gm.Visceras > 0.01f ? $"Gratis\n-{gm.CastigoCalleActual:0}% Comunidad" : $"Gratis\n-1% x {gm.kgPorPuntoTirar:0} kg");
        L.Set(efCanal, gm.Visceras > 0.01f ? $"Gratis\n-{gm.CastigoCanalActual:0}% Agua" : $"Gratis\n-1% x {gm.kgPorPuntoTirar:0} kg");
        txtPistaPatio.color = gm.AlertaVisceras ? colorMalo : Amarillo;
    }

    // ================================================================== TEXTOS FLOTANTES (feedback inmediato)
    class Flot { public Text t; public float vida, max, x, y; }
    readonly List<Flot> flotantes = new List<Flot>();
    RectTransform capaFlotantes;

    /// <summary>Texto que sube y se desvanece (ej. "+$600", "-15% Agua").</summary>
    public void Flotante(string s, bool bueno, float x, float y, float escala)
    {
        if (string.IsNullOrEmpty(s) || !juego.activeSelf) return;
        var t = L.Txt(capaFlotantes, 0, 0, 10, 10, s, bueno ? colorBueno : colorMalo, TextAnchor.MiddleCenter, 0.8f);
        t.resizeTextForBestFit = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.fontSize = Mathf.RoundToInt(30 * L.K * escala);
        t.GetComponent<Outline>().effectDistance = new Vector2(3, -3);
        // no encimar con otros flotantes recientes en el mismo lugar
        foreach (var f in flotantes) if (Mathf.Abs(f.x - x) < 60 && Mathf.Abs(f.y - y) < 30 && f.vida > f.max - 0.6f) y += 34;
        flotantes.Add(new Flot { t = t, vida = duracionFlotante, max = duracionFlotante, x = x, y = y });
    }

    /// <summary>Mensaje grande en el centro (sobrepesca, día nuevo, máquina instalada...).</summary>
    void Aviso(string s, bool bueno)
    {
        Flotante(s, bueno, L.W / 2f, 250, 1.4f);
        Sfx.Sonar(bueno ? "venta" : "alerta");
    }

    // ---------------- aviso GRANDE ("DÍA 2" / "¡A PESCAR!")
    RectTransform rtBanner; CanvasGroup cgBanner; Text txtBannerTitulo, txtBannerSub; float bannerVida = -1f;
    const float BannerDuracion = 2.4f;

    /// <summary>Crea el aviso grande (franja de madera con título enorme).</summary>
    void ConstruirBanner(Transform p)
    {
        rtBanner = L.Llenar(p, "BannerDia");
        cgBanner = rtBanner.gameObject.AddComponent<CanvasGroup>();
        cgBanner.blocksRaycasts = false;
        L.Caja(rtBanner, new Color(0, 0, 0, 0.45f), 0, 250, L.W, 470, "franja");
        txtBannerTitulo = L.Txt(rtBanner, 0, 262, L.W, 400, "", Amarillo, TextAnchor.MiddleCenter, 0.9f);
        txtBannerTitulo.GetComponent<Outline>().effectDistance = new Vector2(5, -5);
        txtBannerSub = L.Txt(rtBanner, 0, 392, L.W, 460, "", Color.white, TextAnchor.MiddleCenter, 0.85f);
        txtBannerSub.GetComponent<Outline>().effectDistance = new Vector2(4, -4);
        rtBanner.gameObject.SetActive(false);
    }

    /// <summary>Muestra el aviso grande unos segundos (no detiene el juego).</summary>
    void MostrarBanner(string titulo, string sub)
    {
        if (!juego.activeSelf) return;
        L.Set(txtBannerTitulo, titulo); L.Set(txtBannerSub, sub);
        bannerVida = 0f;
        rtBanner.gameObject.SetActive(true);
        rtBanner.SetAsLastSibling();
        Sfx.Sonar("banner");
    }

    void ActualizarBanner(float dt)
    {
        if (bannerVida < 0f) return;
        bannerVida += dt;
        float k = bannerVida / BannerDuracion;
        if (k >= 1f) { bannerVida = -1f; rtBanner.gameObject.SetActive(false); return; }
        cgBanner.alpha = k < 0.1f ? k / 0.1f : k > 0.8f ? (1f - k) / 0.2f : 1f;
        float s = k < 0.12f ? Mathf.Lerp(1.6f, 1f, L.Suave(k / 0.12f)) : 1f + (k - 0.12f) * 0.06f;
        txtBannerTitulo.rectTransform.localScale = new Vector3(s, s, 1f);
        float sx = Mathf.Lerp(-120f, 0f, L.Suave(Mathf.Clamp01((k - 0.08f) / 0.15f)));
        txtBannerSub.rectTransform.anchoredPosition = new Vector2(sx * L.K, 0);
    }

    void ActualizarFlotantes(float dt)
    {
        ActualizarBanner(dt);
        for (int i = flotantes.Count - 1; i >= 0; i--)
        {
            var f = flotantes[i];
            f.vida -= dt;
            if (f.vida <= 0f) { Destroy(f.t.gameObject); flotantes.RemoveAt(i); continue; }
            float k = 1f - f.vida / f.max;
            L.Centro(f.t.rectTransform, f.x, f.y - L.Suave(k) * 70f, 10, 10);
            float pop = k < 0.12f ? Mathf.Lerp(0.5f, 1.15f, k / 0.12f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.12f) * 5f));
            f.t.rectTransform.localScale = new Vector3(pop, pop, 1);
            var c = f.t.color; c.a = Mathf.Clamp01(f.vida / 0.4f); f.t.color = c;
        }
    }

    // ================================================================== TARJETAS (MODAL QUE PAUSA)
    RectTransform rtModal, rtPanelModal; CanvasGroup cgModal; Image imgModal; Text txtModalTitulo, txtModalCuerpo;
    Button btnModalA, btnModalB; Action accionA, accionB; bool modalAbierto, pausaAbierta; float modalAnim;
    readonly Queue<Action> colaModales = new Queue<Action>();

    /// <summary>Panel de madera con título, imagen, texto y 1 o 2 botones.</summary>
    void ConstruirModal(Transform p)
    {
        rtModal = L.Llenar(p, "Modal");
        cgModal = rtModal.gameObject.AddComponent<CanvasGroup>();
        L.Caja(rtModal, new Color(0, 0, 0, 0.55f), 0, 0, L.W, L.H, "velo").raycastTarget = true;
        rtPanelModal = L.Llenar(rtModal, "panel");
        L.Panel(rtPanelModal, "panel_madera.png", 368, 150, 1008, 620);
        txtModalTitulo = L.Txt(rtPanelModal, 400, 176, 976, 226, "", Amarillo, TextAnchor.MiddleCenter, 0.72f);
        imgModal = L.Img(rtPanelModal, null, 598, 232, 778, 352, "imagen");
        imgModal.preserveAspect = true;
        txtModalCuerpo = L.Txt(rtPanelModal, 410, 356, 966, 520, "", Color.white, TextAnchor.MiddleCenter, 0.2f);
        txtModalCuerpo.resizeTextMaxSize = Mathf.RoundToInt(23 * L.K);
        btnModalA = L.BotonPixel(rtPanelModal, "boton_verde.png", "", 404, 528, 680, 600, () => ClicModal(true));
        btnModalB = L.BotonPixel(rtPanelModal, "boton_rojo.png", "", 696, 528, 972, 600, () => ClicModal(false));
        rtModal.gameObject.SetActive(false);
    }

    /// <summary>Muestra una tarjeta del GameManager (evento del día, peces pequeños...).</summary>
    void MostrarTarjeta(Tarjeta t)
    {
        Sfx.Sonar("tarjeta");
        AbrirModal(t.titulo, t.texto, string.IsNullOrEmpty(t.imagen) ? null : L.S(t.imagen, 0, true), t.botonA, t.accionA, t.botonB, t.accionB, true);
    }

    /// <summary>Abre la tarjeta (o la forma en cola si ya hay una abierta). Pausa el tiempo del juego.</summary>
    void AbrirModal(string titulo, string cuerpo, Sprite img, string a, Action aa, string b, Action ab, bool pausa)
    {
        if (modalAbierto) { colaModales.Enqueue(() => AbrirModal(titulo, cuerpo, img, a, aa, b, ab, pausa)); return; }
        modalAbierto = true; modalAnim = 0f;
        rtModal.gameObject.SetActive(true);
        rtModal.SetAsLastSibling();
        L.Set(txtModalTitulo, titulo);
        L.Set(txtModalCuerpo, cuerpo);
        imgModal.sprite = img; imgModal.color = Color.white; imgModal.gameObject.SetActive(img != null);
        L.Poner(txtModalCuerpo.rectTransform, 410, img != null ? 356 : 236, 966, 520);
        accionA = aa; accionB = ab;
        L.Texto(btnModalA, a ?? "Entendido");
        btnModalB.gameObject.SetActive(b != null);
        if (b != null) L.Texto(btnModalB, b);
        L.Poner((RectTransform)btnModalA.transform, b == null ? 550 : 404, 528, b == null ? 826 : 680, 600);
        if (pausa) Time.timeScale = 0f;
    }

    /// <summary>Cierra la tarjeta, reanuda el juego y ejecuta la opción elegida.</summary>
    void ClicModal(bool a)
    {
        var acc = a ? accionA : accionB;
        modalAbierto = false; pausaAbierta = false;
        rtModal.gameObject.SetActive(false);
        Time.timeScale = 1f;
        acc?.Invoke();
        if (colaModales.Count > 0 && !modalAbierto) colaModales.Dequeue()?.Invoke();
    }

    void CerrarTodoModal()
    {
        colaModales.Clear();
        if (rtModal != null) rtModal.gameObject.SetActive(false);
        modalAbierto = pausaAbierta = false;
    }

    /// <summary>Animación de entrada "pop" de la tarjeta.</summary>
    void ActualizarModal(float dt)
    {
        if (!modalAbierto) return;
        modalAnim = Mathf.Min(1f, modalAnim + dt * 4f);
        float s = modalAnim < 1f ? 0.7f + 0.3f * Mathf.Sin(modalAnim * Mathf.PI * 0.5f) + Mathf.Sin(modalAnim * Mathf.PI) * 0.08f : 1f;
        rtPanelModal.localScale = new Vector3(s, s, 1f);
        cgModal.alpha = Mathf.Clamp01(modalAnim * 2f);
        if (imgModal.gameObject.activeSelf)
            imgModal.rectTransform.anchoredPosition = new Vector2(0, Mathf.Sin(tiempo * 3f) * 5f);
    }

    void AbrirPausa()
    {
        AbrirModal("PAUSA", "El juego está detenido.\nTeclas 1, 2 y 3: cambiar de apartado.", null,
            "Continuar", null, "Menú principal", MostrarMenu, true);
        pausaAbierta = true;
    }

    // ================================================================== PARTÍCULAS (espuma, pescados volando)
    class Part { public RectTransform rt; public Image img; public Vector2 desde, hasta; public float vida, max, tam0, tam1, arco; public Color c; }
    readonly List<Part> parts = new List<Part>();

    /// <summary>Espuma detrás de la lancha.</summary>
    void Espuma(Vector2 pos, float esc)
    {
        if (Time.timeScale <= 0f) return;
        var img = L.Img(muelleRaiz, Art.Brillo(), 0, 0, 4, 4, "espuma");
        img.transform.SetSiblingIndex(5);
        parts.Add(new Part { rt = img.rectTransform, img = img, desde = pos, hasta = pos + new Vector2(Random.Range(-10f, 10f), Random.Range(-4f, 4f)) * esc * 3f, vida = 1.2f, max = 1.2f, tam0 = 14 * esc + 4, tam1 = 40 * esc + 6, c = new Color(1, 1, 1, 0.8f) });
    }

    /// <summary>Ícono que vuela en arco de un punto a otro (pescado a la caja, vísceras a la cubeta).</summary>
    void Volador(Transform capa, string spr, Vector2 desde, Vector2 hasta, float dur)
    {
        var img = L.Img(capa, L.S(spr, 0, true), 0, 0, 4, 4, "volador");
        img.color = Color.white;
        parts.Add(new Part { rt = img.rectTransform, img = img, desde = desde, hasta = hasta, vida = dur, max = dur, tam0 = 44, tam1 = 36, arco = 70, c = Color.white });
    }

    void ActualizarParticulas(float dt)
    {
        float pdt = dt * Time.timeScale;
        for (int i = parts.Count - 1; i >= 0; i--)
        {
            var p = parts[i];
            p.vida -= pdt;
            if (p.vida <= 0f || p.rt == null) { if (p.rt != null) Destroy(p.rt.gameObject); parts.RemoveAt(i); continue; }
            float k = 1f - p.vida / p.max;
            Vector2 pos = Vector2.Lerp(p.desde, p.hasta, p.arco > 0 ? L.Suave(k) : k);
            pos.y -= Mathf.Sin(k * Mathf.PI) * p.arco;
            float tam = Mathf.Lerp(p.tam0, p.tam1, k);
            L.Centro(p.rt, pos.x, pos.y, tam, tam);
            p.img.color = new Color(p.c.r, p.c.g, p.c.b, p.c.a * (p.arco > 0 ? Mathf.Clamp01((1f - k) * 6f) : 1f - k));
            if (p.arco > 0) p.rt.localRotation = Quaternion.Euler(0, 0, k * 360f);
        }
    }

    // ================================================================== FIN DEL JUEGO
    Image imgFin; Text txtFinTitulo, txtFinCuerpo; RectTransform rtFinPanel; float finAnim;

    /// <summary>Pantalla final: imagen de Marco + hoja con la causa y botones Reintentar / Menú.</summary>
    void ConstruirFin()
    {
        var r = NuevoLienzo("Fin", canvas.transform);
        fin = r.gameObject;
        imgFin = L.Img(r, null, 0, 0, L.W, L.H, "fondo");
        rtFinPanel = L.Llenar(r, "panel");
        L.Panel(rtFinPanel, "panel_papel.png", 318, 360, 1058, 742);
        txtFinTitulo = L.Txt(rtFinPanel, 340, 378, 1036, 428, "", new Color(0.35f, 0.15f, 0.08f), TextAnchor.MiddleCenter, 0.8f, false);
        txtFinCuerpo = L.Txt(rtFinPanel, 350, 432, 1026, 666, "", new Color(0.2f, 0.12f, 0.08f), TextAnchor.MiddleCenter, 0.2f, false);
        txtFinCuerpo.resizeTextMaxSize = Mathf.RoundToInt(21 * L.K);
        L.BotonPixel(rtFinPanel, "boton_verde.png", "Reintentar", 380, 674, 680, 726, Jugar);
        L.BotonPixel(rtFinPanel, "boton_azul.png", "Menú principal", 696, 674, 996, 726, MostrarMenu);
        fin.SetActive(false);
    }

    /// <summary>Muestra la causa del final (o la victoria con el mensaje de economía circular).</summary>
    void MostrarFin(CausaFin c)
    {
        string titulo, texto, img;
        switch (c)
        {
            case CausaFin.Victoria:
                titulo = "¡LO LOGRASTE! ECONOMÍA CIRCULAR";
                texto = "Las vísceras dejaron de ser basura: la máquina las convirtió en composta que regresa a la tierra como abono.\n" +
                        "Eso es la economía circular: lo que antes se tiraba se vuelve un recurso. Ganó la cooperativa, la comunidad y la laguna.";
                img = "fin_victoria.jpg"; break;
            case CausaFin.Quiebra:
                titulo = "QUIEBRA: SE ACABÓ EL DINERO";
                texto = "La cooperativa ya no pudo pagar la gasolina ni tenía pescado para vender.\nVende seguido y no gastes todo a la vez.";
                img = "fin_quiebra.jpg"; break;
            case CausaFin.Comunidad:
                titulo = "LA COMUNIDAD LLEGÓ A 0%";
                texto = "La basura y el olor en la calle hartaron a los vecinos.\nTirar vísceras a la calle es gratis para ti, pero lo paga tu comunidad.";
                img = "fin_social.jpg"; break;
            case CausaFin.Agua:
                titulo = "EL AGUA LLEGÓ A 0%: LAGUNA MUERTA";
                texto = "Sin agua limpia ya no hay mojarra.\nLa sobrepesca y tirar desechos al canal acabaron con la laguna de la que todos viven.";
                img = "fin_agua.jpg"; break;
            default:
                titulo = "5 DÍAS... SIN MÁQUINA DE COMPOSTA";
                texto = "Sobreviviste, pero las vísceras siguieron siendo basura.\nCompra la máquina de composta para cerrar el ciclo y ganar.";
                img = "fin_social.jpg"; break;
        }
        CerrarTodoModal();
        Time.timeScale = 1f;
        bannerVida = -1f; rtBanner.gameObject.SetActive(false);
        imgFin.sprite = L.S(img); imgFin.color = Color.white;
        L.Set(txtFinTitulo, titulo);
        L.Set(txtFinCuerpo, texto + "\n\n" +
            $"Día {gm.Dia}  ·  Dinero ${gm.Dinero:N0}  ·  Comunidad {gm.Comunidad:0}%  ·  Agua {gm.Agua:0}%");
        fin.SetActive(true);
        fin.transform.SetAsLastSibling();
        finAnim = 0f;
        Sfx.Sonar(c == CausaFin.Victoria ? "victoria" : "derrota");
    }

    /// <summary>La hoja sube desde abajo y la imagen se acerca un poco.</summary>
    void ActualizarFin(float dt)
    {
        if (!fin.activeSelf) return;
        finAnim = Mathf.Min(1f, finAnim + dt * 1.5f);
        rtFinPanel.anchoredPosition = new Vector2(0, -(1f - L.Suave(finAnim)) * 400f * L.K);
        float z = 1.06f - 0.06f * L.Suave(Mathf.Min(1f, finAnim * 0.5f));
        imgFin.rectTransform.localScale = new Vector3(z, z, 1f);
    }
}
