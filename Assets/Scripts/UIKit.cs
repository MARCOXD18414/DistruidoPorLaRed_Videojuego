using System;
using UnityEngine;
using UnityEngine.UI;

// Ayudantes para construir la interfaz por código (resolución base 1280x720, origen arriba-izquierda).
public static class UIKit
{
    // Tipografía: Bahnschrift para títulos/números (moderna, legible) y Segoe UI para texto.
    // Son fuentes de Windows 10/11; si faltan se usa Arial.
    static Font _font, _titulo;
    public static Font Font
    {
        get
        {
            if (_font == null) _font = OsFont(new[] { "Segoe UI", "Segoe UI Symbol", "Arial" });
            return _font;
        }
    }
    public static Font Titulo
    {
        get
        {
            if (_titulo == null) _titulo = OsFont(new[] { "Bahnschrift", "Segoe UI", "Segoe UI Symbol", "Arial" });
            return _titulo;
        }
    }

    static Font OsFont(string[] nombres)
    {
        Font f = null;
        try { f = Font.CreateDynamicFontFromOSFont(nombres, 32); } catch { }
        return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // Paleta
    public static readonly Color Fondo = new Color(0.07f, 0.11f, 0.16f, 0.96f);
    public static readonly Color Tarjeta = new Color(0.13f, 0.19f, 0.26f, 1f);
    public static readonly Color TarjetaClara = new Color(0.18f, 0.25f, 0.33f, 1f);
    public static readonly Color TextoSuave = new Color(0.72f, 0.79f, 0.86f);
    public static readonly Color Acento = new Color(0.36f, 0.82f, 0.95f);
    public static readonly Color Boton = new Color(0.2f, 0.47f, 0.7f);
    public static readonly Color BotonVerde = new Color(0.16f, 0.6f, 0.38f);
    public static readonly Color BotonRojo = new Color(0.75f, 0.27f, 0.22f);
    public static readonly Color BotonGris = new Color(0.3f, 0.36f, 0.42f);
    public static readonly Color Amarillo = new Color(1f, 0.8f, 0.3f);
    public static readonly Color Rojo = new Color(1f, 0.45f, 0.4f);
    public static readonly Color Verde = new Color(0.45f, 0.88f, 0.55f);

    public static RectTransform Obj(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static RectTransform Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    public static RectTransform Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static Image Box(Transform p, float x, float y, float w, float h, Color c, string name = "box")
    {
        var rt = Place(Obj(name, p), x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    // Tarjeta con borde superior de color y título.
    public static Transform Card(Transform p, string titulo, float x, float y, float w, float h, Color acento)
    {
        var bg = Box(p, x, y, w, h, Tarjeta, "card");
        Box(bg.transform, 0, 0, w, 4, acento, "borde");
        if (!string.IsNullOrEmpty(titulo))
            Label(bg.transform, titulo.ToUpper(), 14, 8, w - 28, 24, 15, acento, TextAnchor.MiddleLeft, FontStyle.Bold, true);
        return bg.transform;
    }

    public static Image Icon(Transform p, Sprite s, float x, float y, float size)
    {
        var img = Box(p, x, y, size, size, Color.white, "icon");
        img.sprite = s;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    public static Image Full(Transform p, Color c, string name = "full")
    {
        var rt = Stretch(Obj(name, p));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    public static Text Label(Transform p, string s, float x, float y, float w, float h, int size, Color c,
        TextAnchor a = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, bool titulo = false)
    {
        var rt = Place(Obj("txt", p), x, y, w, h);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = titulo ? Titulo : Font; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.lineSpacing = 1.05f;
        return t;
    }

    public static Button Btn(Transform p, string s, float x, float y, float w, float h, Action onClick, Color? color = null, int size = 16)
    {
        var img = Box(p, x, y, w, h, Color.white, "btn");
        var b = img.gameObject.AddComponent<Button>();
        var col = color ?? Boton;
        var cb = b.colors;
        cb.normalColor = col;
        cb.highlightedColor = Color.Lerp(col, Color.white, 0.2f);
        cb.pressedColor = Color.Lerp(col, Color.black, 0.25f);
        cb.selectedColor = col;
        cb.disabledColor = new Color(0.22f, 0.25f, 0.29f, 1f);
        cb.fadeDuration = 0.06f;
        b.colors = cb;
        b.targetGraphic = img;
        b.onClick.AddListener(() => { onClick?.Invoke(); Sfx.ClickGlobal(); });
        var t = Label(img.transform, s, 0, 0, w, h, size, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
        Stretch(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(6, 0); t.rectTransform.offsetMax = new Vector2(-6, 0);
        return b;
    }

    public static void SetBtnText(Button b, string s)
    {
        var t = b.GetComponentInChildren<Text>();
        if (t.text != s) t.text = s;
    }

    public class Bar
    {
        public RectTransform fill;
        public Image fillImg;
        public Text valor;
        public void Set(float v01, string txt, Color c)
        {
            v01 = Mathf.Clamp01(v01);
            fill.anchorMax = new Vector2(Mathf.Max(0.02f, v01), 1);
            fillImg.color = c;
            if (valor != null) valor.text = txt;
        }
    }

    public static Bar MakeBar(Transform p, float x, float y, float w, float h, bool conTexto = true)
    {
        var bg = Box(p, x, y, w, h, new Color(0, 0, 0, 0.45f), "barbg");
        var fillRt = Obj("fill", bg.transform);
        fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = new Vector2(0.5f, 1);
        fillRt.offsetMin = new Vector2(2, 2); fillRt.offsetMax = new Vector2(-2, -2);
        var fi = fillRt.gameObject.AddComponent<Image>();
        Text val = null;
        if (conTexto)
        {
            val = Label(bg.transform, "", 0, 0, w, h, 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            Stretch(val.rectTransform);
            var sh = val.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.7f);
        }
        return new Bar { fill = fillRt, fillImg = fi, valor = val };
    }

    public static Color ColorBarra(float v01)
    {
        if (v01 > 0.6f) return new Color(0.27f, 0.75f, 0.42f);
        if (v01 > 0.3f) return new Color(0.95f, 0.68f, 0.18f);
        return new Color(0.9f, 0.28f, 0.24f);
    }

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
}
