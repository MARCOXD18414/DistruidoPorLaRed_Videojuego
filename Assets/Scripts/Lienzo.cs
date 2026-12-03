// =====================================================================================
//  Lienzo.cs
//  Ayudantes para construir la interfaz encima de las imágenes de Marco.
//  Todas las posiciones se escriben en PÍXELES DE LA IMAGEN ORIGINAL (1376 x 768),
//  así los botones y textos quedan exactamente donde están dibujados, a cualquier
//  resolución (el Canvas escala a 1920x1080, Match 0.5).
// =====================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class Lienzo
{
    public const float W = 1376f, H = 768f;
    /// <summary>Unidades de Canvas por píxel de imagen (1080 / 768).</summary>
    public const float K = 1080f / 768f;

    // ------------------------------------------------------------------ IMÁGENES (StreamingAssets/Juego)
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    /// <summary>Carga una imagen de StreamingAssets/Juego como Sprite. borde > 0 = 9-slice.</summary>
    public static Sprite S(string archivo, float borde = 0f, bool pixel = false)
    {
        string clave = archivo + "|" + borde + "|" + pixel;
        if (cache.TryGetValue(clave, out var s)) return s;
        string ruta = Path.Combine(Application.streamingAssetsPath, "Juego", archivo);
        if (!File.Exists(ruta)) { Debug.LogWarning("Falta imagen: " + ruta); cache[clave] = null; return null; }
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(ruta));
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = pixel ? FilterMode.Point : FilterMode.Bilinear;
        s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(borde, borde, borde, borde));
        s.name = archivo;
        cache[clave] = s;
        return s;
    }

    // ------------------------------------------------------------------ POSICIONES
    /// <summary>Crea un hijo que ocupa el rectángulo (x0,y0)-(x1,y1) de la imagen.</summary>
    public static RectTransform Zona(Transform p, float x0, float y0, float x1, float y1, string nombre = "zona")
    {
        var go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(p, false);
        var rt = (RectTransform)go.transform;
        Poner(rt, x0, y0, x1, y1);
        return rt;
    }

    public static void Poner(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0 / W, 1f - y1 / H);
        rt.anchorMax = new Vector2(x1 / W, 1f - y0 / H);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>Coloca por centro y tamaño (en píxeles de imagen).</summary>
    public static void Centro(RectTransform rt, float cx, float cy, float w, float h)
        => Poner(rt, cx - w / 2f, cy - h / 2f, cx + w / 2f, cy + h / 2f);

    public static RectTransform Llenar(Transform p, string nombre = "lleno")
    {
        var rt = Zona(p, 0, 0, W, H, nombre);
        return rt;
    }

    // ------------------------------------------------------------------ PIEZAS
    public static Image Img(Transform p, Sprite s, float x0, float y0, float x1, float y1, string nombre = "img")
    {
        var img = Zona(p, x0, y0, x1, y1, nombre).gameObject.AddComponent<Image>();
        img.sprite = s;
        img.raycastTarget = false;
        if (s == null) img.color = new Color(0, 0, 0, 0);
        return img;
    }

    public static Image Caja(Transform p, Color c, float x0, float y0, float x1, float y1, string nombre = "caja")
    {
        var img = Zona(p, x0, y0, x1, y1, nombre).gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Panel 9-slice de pixel art (panel_madera, panel_teal, panel_papel, panel_alerta, boton_*).</summary>
    public static Image Panel(Transform p, string archivo, float x0, float y0, float x1, float y1, float escalaBorde = 2f)
    {
        var img = Img(p, S(archivo, archivo.StartsWith("boton_") ? 16 : 32, true), x0, y0, x1, y1, archivo);
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f / escalaBorde;
        return img;
    }

    /// <summary>Texto con contorno oscuro (estilo pixel) que se ajusta al alto de la zona.</summary>
    public static Text Txt(Transform p, float x0, float y0, float x1, float y1, string s, Color c,
        TextAnchor a = TextAnchor.MiddleCenter, float escala = 0.8f, bool contorno = true)
    {
        var t = Zona(p, x0, y0, x1, y1, "txt").gameObject.AddComponent<Text>();
        t.font = UIKit.Titulo;
        t.fontStyle = FontStyle.Bold;
        t.text = s;
        t.color = c;
        t.alignment = a;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 6;
        t.resizeTextMaxSize = Mathf.Max(8, Mathf.RoundToInt((y1 - y0) * K * escala));
        t.fontSize = t.resizeTextMaxSize;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        if (contorno)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.05f, 0.04f, 0.04f, 0.95f);
            o.effectDistance = new Vector2(2f, -2f);
        }
        return t;
    }

    /// <summary>
    /// Botón invisible encima del botón dibujado en la imagen. Al pasar el mouse se aclara
    /// y al presionar se oscurece (así se nota que es clicable sin tapar el dibujo).
    /// </summary>
    public static Button Boton(Transform p, float x0, float y0, float x1, float y1, Action alClic, string nombre = "boton")
    {
        var img = Zona(p, x0, y0, x1, y1, nombre).gameObject.AddComponent<Image>();
        img.color = Color.white;
        var b = img.gameObject.AddComponent<Button>();
        var cb = b.colors;
        cb.normalColor = new Color(1, 1, 1, 0f);
        cb.highlightedColor = new Color(1, 1, 1, 0.16f);
        cb.selectedColor = new Color(1, 1, 1, 0f);
        cb.pressedColor = new Color(0, 0, 0, 0.28f);
        cb.disabledColor = new Color(0.05f, 0.05f, 0.08f, 0.55f);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.targetGraphic = img;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => { alClic?.Invoke(); Sfx.ClickGlobal(); });
        img.gameObject.AddComponent<Rebote>();
        return b;
    }

    /// <summary>Botón visible hecho con los sprites de botón del paquete (9-slice).</summary>
    public static Button BotonPixel(Transform p, string archivo, string texto, float x0, float y0, float x1, float y1, Action alClic, Color? colorTexto = null)
    {
        var img = Panel(p, archivo, x0, y0, x1, y1, 1.2f);
        img.raycastTarget = true;
        var b = img.gameObject.AddComponent<Button>();
        var cb = b.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
        cb.pressedColor = new Color(0.75f, 0.75f, 0.75f);
        cb.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.8f);
        b.colors = cb;
        b.navigation = new Navigation { mode = Navigation.Mode.None };
        b.onClick.AddListener(() => { alClic?.Invoke(); Sfx.ClickGlobal(); });
        var t = Txt(img.transform, 0, 0, W, H, texto, colorTexto ?? Color.white, TextAnchor.MiddleCenter, 0.5f);
        t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(10, 4); t.rectTransform.offsetMax = new Vector2(-10, -4);
        t.resizeTextMaxSize = Mathf.RoundToInt((y1 - y0) * K * 0.42f);
        img.gameObject.AddComponent<Rebote>();
        return b;
    }

    public static void Texto(Button b, string s)
    {
        var t = b.GetComponentInChildren<Text>();
        if (t != null && t.text != s) t.text = s;
    }

    public static void Set(Text t, string s) { if (t != null && t.text != s) t.text = s; }

    public static float Suave(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
}

/// <summary>Pequeña animación al pasar el mouse / presionar (no depende de Time.timeScale).</summary>
public class Rebote : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public float escalaHover = 1.04f;
    float objetivo = 1f, actual = 1f;
    Selectable sel;
    void Awake() { sel = GetComponent<Selectable>(); }
    public void OnPointerEnter(PointerEventData e) { if (sel == null || sel.interactable) objetivo = escalaHover; }
    public void OnPointerExit(PointerEventData e) { objetivo = 1f; }
    public void OnPointerDown(PointerEventData e) { if (sel == null || sel.interactable) objetivo = 0.95f; }
    public void OnPointerUp(PointerEventData e) { objetivo = escalaHover; }
    void OnDisable() { objetivo = actual = 1f; transform.localScale = Vector3.one; }
    void Update()
    {
        actual = Mathf.MoveTowards(actual, objetivo, Time.unscaledDeltaTime * 1.2f);
        transform.localScale = new Vector3(actual, actual, 1f);
    }
}

/// <summary>Barra donde se hace clic o se arrastra para elegir un valor 0..1 (volúmenes).</summary>
public class ClickBarra : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    public Action<float> alCambiar;
    public void OnPointerDown(PointerEventData e) => Calcular(e);
    public void OnDrag(PointerEventData e) => Calcular(e);
    void Calcular(PointerEventData e)
    {
        var rt = (RectTransform)transform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p))
            alCambiar?.Invoke(Mathf.Clamp01((p.x - rt.rect.xMin) / rt.rect.width));
    }
}

/// <summary>Se activa cuando el mouse entra (para mover el cursor-pez de Opciones).</summary>
public class AlPasar : MonoBehaviour, IPointerEnterHandler
{
    public Action accion;
    public void OnPointerEnter(PointerEventData e) => accion?.Invoke();
}

