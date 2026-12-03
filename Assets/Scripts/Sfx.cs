// =====================================================================================
//  Sfx.cs
//  Sonidos generados por código (sin archivos de audio) + música de fondo + olas.
//  TODO está afinado en Do mayor pentatónica (Do Re Mi Sol La): así cualquier sonido
//  que caiga encima de la música suena en armonía con ella.
//  Escucha los eventos del GameManager; no modifica la simulación.
// =====================================================================================
using System.Collections.Generic;
using UnityEngine;

public class Sfx : MonoBehaviour
{
    static Sfx inst;
    public static void ClickGlobal() { if (inst != null) inst.Play(inst.click, 0.8f); }
    public static void Sonar(string nombre) { if (inst != null) inst.PlayNombre(nombre); }

    [Range(0f, 1f)] public float volumenEfectos = 0.85f;
    [Range(0f, 1f)] public float volumenMusica = 0.6f;

    AudioSource src, ambiente, musica;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    AudioClip click;
    float ultimoCorte;
    int notaCorte;

    // ---------------- escala (Hz). Do mayor pentatónica
    const float C2 = 65.41f, G2 = 98.00f, A2 = 110.00f;
    const float C3 = 130.81f, D3 = 146.83f, E3 = 164.81f, G3 = 196.00f, A3 = 220.00f;
    const float C4 = 261.63f, D4 = 293.66f, E4 = 329.63f, G4 = 392.00f, A4 = 440.00f;
    const float C5 = 523.25f, D5 = 587.33f, E5 = 659.25f, G5 = 783.99f, A5 = 880.00f;
    const float C6 = 1046.50f;
    static readonly float[] Pentatonica = { C5, D5, E5, G5, A5 };

    enum Timbre { Marimba, Campana, Suave, Metal }

    void Awake()
    {
        inst = this;
        // sin un AudioListener en la escena Unity no reproduce NADA (la cámara se crea por código sin él)
        if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
    }

    void Start()
    {
        src = gameObject.AddComponent<AudioSource>();
        ambiente = gameObject.AddComponent<AudioSource>();
        musica = gameObject.AddComponent<AudioSource>();

        click = Notas("click", Timbre.Marimba, 0.18f, 0.35f, 0f, C6);

        // dinero / logros
        Add(Notas("venta", Timbre.Campana, 0.35f, 0.45f, 0.06f, C5, E5, G5, C6));
        Add(Notas("mejora", Timbre.Marimba, 0.45f, 0.5f, 0.08f, C4, G4, C5, E5, G5));
        Add(Notas("limpiar", Timbre.Campana, 0.4f, 0.4f, 0.055f, C5, D5, E5, G5, A5, C6));
        Add(Mezcla("maquina", Notas(null, Timbre.Metal, 0.5f, 0.45f, 0.1f, C3, G3, C4, E4, G4), Motor(null, 0.9f, C2, 0.35f)));
        Add(Notas("banner", Timbre.Metal, 0.6f, 0.5f, 0.12f, G3, C4, E4, G4, C5));
        Add(Acorde("tarjeta", Timbre.Suave, 0.9f, 0.35f, 0.05f, C4, E4, G4, C5));
        Add(Acorde("victoria", Timbre.Campana, 1.6f, 0.45f, 0.11f, C4, E4, G4, C5, E5, G5, C6));

        // problemas (siguen en la escala, pero bajan)
        Add(Notas("malo", Timbre.Suave, 0.35f, 0.5f, 0.13f, G3, E3, C3));
        Add(Notas("alerta", Timbre.Suave, 0.22f, 0.4f, 0.11f, E5, C5, E5, C5));
        Add(Notas("derrota", Timbre.Suave, 0.7f, 0.45f, 0.3f, A4, G4, E4, D4, C4));

        // mundo
        Add(Mezcla("motor", Motor(null, 1.4f, C2, 0.5f), Ruido(null, 1.2f, 0.12f, 0.02f, true)));
        Add(Mezcla("llegada", Notas(null, Timbre.Marimba, 0.4f, 0.45f, 0.08f, G4, A4, C5, D5), Ruido(null, 0.5f, 0.18f, 0.05f, false)));
        Add(Notas("limpio", Timbre.Marimba, 0.3f, 0.35f, 0.07f, E5, G5));
        Add(Mezcla("calle", Ruido(null, 0.25f, 0.4f, 0.015f, false), Notas(null, Timbre.Suave, 0.3f, 0.4f, 0.1f, G3, C3)));
        Add(Mezcla("canal", Ruido(null, 0.6f, 0.35f, 0.08f, false), Notas(null, Timbre.Suave, 0.3f, 0.4f, 0.1f, E3, C3)));
        Add(Mezcla("pestana", Ruido(null, 0.3f, 0.12f, 0.03f, true), Notas(null, Timbre.Marimba, 0.2f, 0.18f, 0f, G5)));
        for (int i = 0; i < Pentatonica.Length; i++)
            Add(Mezcla("corte" + i, Ruido(null, 0.06f, 0.18f, 0.03f, false), Notas(null, Timbre.Marimba, 0.15f, 0.18f, 0f, Pentatonica[i])));

        // ---------------- audio de Epidemic Sound (Assets/Resources/Audio). Si falta, se usa el generado.
        var olasReal = Resources.Load<AudioClip>("Audio/olas");
        var musicaReal = Resources.Load<AudioClip>("Audio/musica");   // "Sailing Down The Aurora (Latin Version)", en Do mayor
        hayMusicaReal = musicaReal != null;
        CargarReal("motor", 2.6f, 0.9f);
        CargarReal("chapuzon", 1.2f, 0.8f);
        CargarReal("bolsa", 1.0f, 0.9f);
        CargarReal("escoba", 2.0f, 0.8f);
        CargarReal("maquina", 2.5f, 0.6f);
        CargarReal("caja", 1.2f, 0.7f);
        CargarReal("cuchillo", 0.3f, 0.5f);
        for (int i = 0; i < pool.Length; i++) pool[i] = gameObject.AddComponent<AudioSource>();
        var prot = Resources.Load<AudioClip>("Audio/protesta");
        if (prot != null) { protesta = gameObject.AddComponent<AudioSource>(); protesta.clip = prot; protesta.loop = true; protesta.volume = 0f; protesta.Play(); }

        ambiente.clip = olasReal != null ? olasReal : Olas();
        ambiente.loop = true;
        ambiente.Play();

        musica.clip = musicaReal != null ? musicaReal : Musica();
        musica.loop = true;
        musica.Play();

        var gm = GameManager.Instance;
        if (gm != null)
        {
            // (la UI suena en avisos, tarjetas, acciones y fin; aquí solo lo propio del mundo)
            gm.OnFlotanteMuelle += (s, b) => PlayNombre("llegada");
            gm.OnFlotanteProceso += (s, b) => PlayNombre("limpio");
            gm.OnMaquinaComprada += () => PlayNombre("maquina");
        }
    }

    void Add(AudioClip c) { clips[c.name] = c; }

    /// <summary>Solo para pruebas: guarda todos los sonidos y la música como .wav en una carpeta.</summary>
    public static void ExportarWav(string carpeta)
    {
        if (inst == null) return;
        System.IO.Directory.CreateDirectory(carpeta);
        var todos = new List<AudioClip>(inst.clips.Values) { inst.click };
        if (!inst.hayMusicaReal) todos.Add(inst.musica.clip);
        foreach (var c in todos)
        {
            var d = new float[c.samples]; c.GetData(d, 0);
            using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(carpeta, c.name + ".wav"))))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + d.Length * 2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(c.frequency); w.Write(c.frequency * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(d.Length * 2);
                foreach (var v in d) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32000));
            }
        }
    }

    // ---------------- sonidos grabados (recortados: empiezan donde arranca el sonido y duran 'dur' s)
    class Real { public AudioClip clip; public float inicio, dur, vol; }
    readonly Dictionary<string, Real> reales = new Dictionary<string, Real>();
    readonly AudioSource[] pool = new AudioSource[5];
    readonly float[] finPool = new float[5];
    readonly float[] volPool = new float[5];
    AudioSource protesta;
    bool hayMusicaReal;

    // qué grabación acompaña a cada sonido (las notas generadas siguen sonando encima, en Do)
    static readonly Dictionary<string, string> Acompana = new Dictionary<string, string>
    {
        { "motor", "motor" }, { "llegada", "chapuzon" }, { "canal", "chapuzon" }, { "calle", "bolsa" },
        { "calles", "escoba" }, { "playa", "chapuzon" }, { "maquina", "maquina" },
        { "cobro", "caja" }, { "corte", "cuchillo" },
    };

    void CargarReal(string nombre, float dur, float vol)
    {
        var c = Resources.Load<AudioClip>("Audio/" + nombre);
        if (c == null) return;
        float inicio = 0f;
        if (c.loadType == AudioClipLoadType.DecompressOnLoad && c.LoadAudioData())
        {
            var d = new float[c.samples * c.channels];
            if (c.GetData(d, 0))
            {
                float pico = 0f;
                foreach (var v in d) pico = Mathf.Max(pico, Mathf.Abs(v));
                for (int i = 0; i < d.Length; i++)
                    if (Mathf.Abs(d[i]) > pico * 0.25f) { inicio = Mathf.Max(0f, (float)(i / c.channels) / c.frequency - 0.03f); break; }
            }
        }
        reales[nombre] = new Real { clip = c, inicio = inicio, dur = Mathf.Min(dur, c.length - inicio), vol = vol };
        Debug.Log($"[Sfx] {nombre}: {c.length:0.0} s, empieza en {inicio:0.00} s ({c.loadType})");
    }

    void PlayReal(string nombre)
    {
        if (!reales.TryGetValue(nombre, out var r)) return;
        int k = 0;
        for (int i = 0; i < pool.Length; i++) if (!pool[i].isPlaying) { k = i; break; }
        var s = pool[k];
        s.clip = r.clip; s.time = r.inicio; s.volume = r.vol * volumenEfectos;
        volPool[k] = r.vol; finPool[k] = Time.unscaledTime + r.dur;
        s.Play();
    }

    void Update()
    {
        if (src != null) src.volume = volumenEfectos;
        if (ambiente != null) ambiente.volume = volumenMusica * 0.35f;
        if (musica != null) musica.volume = volumenMusica * (hayMusicaReal ? 0.6f : 0.55f);
        // recortes: se apagan suave al final
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] == null || !pool[i].isPlaying) continue;
            float falta = finPool[i] - Time.unscaledTime;
            if (falta <= 0f) pool[i].Stop();
            else pool[i].volume = volPool[i] * volumenEfectos * Mathf.Clamp01(falta / 0.35f);
        }
        // gentío protestando mientras la comunidad está muy baja
        if (protesta != null)
        {
            var gm = GameManager.Instance;
            bool hay = gm != null && gm.JuegoActivo && gm.Comunidad < gm.umbralProtesta + 15f;
            float meta = hay ? volumenEfectos * 0.35f : 0f;
            protesta.volume = Mathf.MoveTowards(protesta.volume, meta, Time.unscaledDeltaTime * 0.3f);
        }
    }

    void PlayNombre(string n)
    {
        if (n == "evento") n = "banner";
        if (n == "corte" && Time.unscaledTime - ultimoCorte < 0.15f) return;
        if (Acompana.TryGetValue(n, out var real) && reales.ContainsKey(real))
        {
            PlayReal(real);
            if (n == "motor") return;   // el motor grabado ya lo dice todo
        }
        if (n == "calles" || n == "playa") n = "limpiar";
        if (n == "cobro") n = "venta";
        if (n == "corte")
        {
            // pescado volando: notas de la escala que van subiendo (una cada 0.15 s como máximo)
            if (Time.unscaledTime - ultimoCorte < 0.15f) return;
            ultimoCorte = Time.unscaledTime;
            notaCorte = (notaCorte + 1 + Random.Range(0, 2)) % Pentatonica.Length;
            n = "corte" + notaCorte;
        }
        if (clips.TryGetValue(n, out var c)) Play(c, 1f);
        else Play(click, 0.8f);
    }

    void Play(AudioClip c, float vol) { if (c != null && src != null) src.PlayOneShot(c, vol); }

    // ================================================================== SÍNTESIS
    const int Rate = 44100;

    /// <summary>Muestra de un instrumento a la frecuencia f, en el instante t (s).</summary>
    static float Voz(Timbre tb, float f, float t, float dur)
    {
        float w = 2 * Mathf.PI * f * t;
        float ataque = Mathf.Min(1f, t / 0.004f);
        switch (tb)
        {
            case Timbre.Marimba:   // golpe de madera: fundamental + 4º armónico que se apaga rápido
                return ataque * (Mathf.Sin(w) * Mathf.Exp(-t * 7f) + 0.35f * Mathf.Sin(w * 4f) * Mathf.Exp(-t * 30f));
            case Timbre.Campana:   // brillo de moneda
                return ataque * (Mathf.Sin(w) * Mathf.Exp(-t * 4f) + 0.4f * Mathf.Sin(w * 2f) * Mathf.Exp(-t * 6f) + 0.2f * Mathf.Sin(w * 3.01f) * Mathf.Exp(-t * 9f));
            case Timbre.Metal:     // fanfarria suave (como trompeta de juguete)
            {
                float env = Mathf.Min(1f, t / 0.02f) * Mathf.Clamp01(1f - t / dur);
                return env * (Mathf.Sin(w) + 0.5f * Mathf.Sin(w * 2f) + 0.3f * Mathf.Sin(w * 3f) + 0.15f * Mathf.Sin(w * 4f)) * 0.55f;
            }
            default:               // Suave: triángulo redondeado
            {
                float env = Mathf.Min(1f, t / 0.01f) * Mathf.Clamp01(1f - t / dur);
                float tri = Mathf.Asin(Mathf.Sin(w)) * 0.6366f;
                return env * (tri * 0.7f + Mathf.Sin(w) * 0.3f);
            }
        }
    }

    /// <summary>Notas una tras otra (arpegio). paso = segundos entre notas; cada nota suena 'dur'.</summary>
    static AudioClip Notas(string nombre, Timbre tb, float dur, float vol, float paso, params float[] notas)
    {
        int total = (int)(Rate * (paso * (notas.Length - 1) + dur)) + 1;
        var data = new float[total];
        for (int n = 0; n < notas.Length; n++)
        {
            int ini = (int)(Rate * paso * n);
            int len = (int)(Rate * dur);
            for (int i = 0; i < len && ini + i < total; i++)
                data[ini + i] += Voz(tb, notas[n], (float)i / Rate, dur) * vol;
        }
        return Clip(nombre, data);
    }

    /// <summary>Acorde que se arpegia muy rápido y se queda sonando.</summary>
    static AudioClip Acorde(string nombre, Timbre tb, float dur, float vol, float paso, params float[] notas)
        => Notas(nombre, tb, dur, vol / Mathf.Sqrt(notas.Length) * 1.6f, paso, notas);

    /// <summary>Motor de lancha: zumbido grave en Do con vaivén.</summary>
    static AudioClip Motor(string nombre, float dur, float f, float vol)
    {
        int total = (int)(Rate * dur);
        var data = new float[total];
        float fase = 0f;
        for (int i = 0; i < total; i++)
        {
            float t = (float)i / Rate;
            float env = Mathf.Min(1f, t / 0.15f) * Mathf.Clamp01((dur - t) / 0.5f);
            fase += 2 * Mathf.PI * f * (1f + 0.03f * Mathf.Sin(t * 30f)) / Rate;
            float s = Mathf.Sin(fase) + 0.5f * Mathf.Sin(fase * 1.5f) + 0.25f * Mathf.Sin(fase * 2f);   // Do + Sol + Do
            data[i] = s * env * vol * (0.75f + 0.25f * Mathf.Sin(t * 22f));
        }
        return Clip(nombre, data);
    }

    /// <summary>Ruido filtrado: chapuzón, golpe o barrido (whoosh).</summary>
    static AudioClip Ruido(string nombre, float dur, float vol, float caida, bool barrido)
    {
        int total = (int)(Rate * dur);
        var data = new float[total];
        var r = new System.Random(nombre == null ? 3 : nombre.Length);
        float lp = 0f;
        for (int i = 0; i < total; i++)
        {
            float t = (float)i / Rate;
            float k = barrido ? Mathf.Lerp(0.02f, 0.35f, Mathf.Sin(Mathf.PI * t / dur)) : 0.25f;
            lp += ((float)(r.NextDouble() * 2 - 1) - lp) * k;
            float env = barrido ? Mathf.Sin(Mathf.PI * t / dur) : Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t / Mathf.Max(0.005f, caida));
            data[i] = lp * env * vol;
        }
        return Clip(nombre, data);
    }

    static AudioClip Mezcla(string nombre, AudioClip a, AudioClip b)
    {
        var da = new float[a.samples]; a.GetData(da, 0);
        var db = new float[b.samples]; b.GetData(db, 0);
        var d = new float[Mathf.Max(da.Length, db.Length)];
        for (int i = 0; i < d.Length; i++) d[i] = (i < da.Length ? da[i] : 0f) + (i < db.Length ? db[i] : 0f);
        return Clip(nombre, d);
    }

    static AudioClip Clip(string nombre, float[] data)
    {
        float pico = 0f;
        foreach (var v in data) pico = Mathf.Max(pico, Mathf.Abs(v));
        float k = pico > 0.8f ? 0.8f / pico : 1f;   // sin saturar cuando las notas se enciman
        for (int i = 0; i < data.Length; i++) data[i] *= k;
        var clip = AudioClip.Create(nombre ?? "tmp", data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ================================================================== MÚSICA
    /// <summary>
    /// Música tranquila de costa (≈20 s en bucle, 96 BPM): bajo + marimba arpegiada + shaker.
    /// Acordes Do – Lam – Fa – Sol; la melodía usa solo la pentatónica de Do, igual que los efectos.
    /// </summary>
    static AudioClip Musica()
    {
        const int rate = 22050;
        const float bpm = 96f;
        float negra = 60f / bpm;
        int compases = 8;
        int total = (int)(rate * negra * 4 * compases);
        var data = new float[total];

        float[][] acordes =
        {
            new[] { C3, E3, G3, C4 },          // Do
            new[] { A2, C3, E3, A3 },          // La menor
            new[] { 87.31f, A2, C3, 174.61f }, // Fa
            new[] { G2, 123.47f, D3, G3 },     // Sol
        };
        float[] bajos = { C2, A2 * 0.5f, 43.65f, 49.00f };
        // melodía (índices en la pentatónica, -1 = silencio), 8 corcheas por compás
        int[] melodia =
        {
            4, -1, 2, -1, 3, 2, 0, -1,   1, -1, 2, -1, 0, -1, -1, -1,
            2, -1, 3, -1, 4, 3, 2, -1,   1, -1, 0, -1, 1, -1, -1, -1,
        };
        float[] pent = { C5, D5, E5, G5, A5 };
        var r = new System.Random(11);
        float lp = 0f;

        for (int c = 0; c < compases; c++)
        {
            int a = c % 4;
            for (int ch = 0; ch < 8; ch++)   // corcheas
            {
                int ini = (int)(rate * (c * 4 + ch * 0.5f) * negra);
                float durNota = negra * 1.5f;
                int len = (int)(rate * durNota);
                // arpegio de marimba (acorde)
                float fa = acordes[a][ch % 4] * 2f;
                // bajo en tiempos 1 y 3
                bool bajo = ch == 0 || ch == 4;
                // melodía solo en la segunda mitad de cada vuelta de 4 compases
                int m = melodia[(c % 4) * 8 + ch];
                bool conMelodia = c >= 4 && m >= 0;
                for (int i = 0; i < len && ini + i < total; i++)
                {
                    float t = (float)i / rate;
                    float s = Voz(Timbre.Marimba, fa, t, durNota) * 0.16f;
                    if (bajo) s += Mathf.Sin(2 * Mathf.PI * bajos[a] * 2f * t) * Mathf.Exp(-t * 2.5f) * Mathf.Min(1f, t / 0.01f) * 0.32f;
                    if (conMelodia) s += Voz(Timbre.Campana, pent[m], t, durNota) * 0.12f;
                    data[ini + i] += s;
                }
            }
        }
        // shaker suave en los contratiempos
        for (int i = 0; i < total; i++)
        {
            float tb = (i / (float)rate) / (negra * 0.5f);
            float fr = tb - Mathf.Floor(tb);
            bool contra = ((int)tb) % 2 == 1;
            lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.6f;
            float hp = (float)(r.NextDouble() * 2 - 1) - lp;
            if (contra) data[i] += hp * Mathf.Exp(-fr * 18f) * 0.035f;
            data[i] = Mathf.Clamp(data[i], -1f, 1f);
        }
        var clip = AudioClip.Create("musica", total, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Ruido filtrado que sube y baja como olas (8 s, en bucle).
    static AudioClip Olas()
    {
        const int rate = 22050;
        int n = rate * 8;
        var data = new float[n];
        var r = new System.Random(7);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float ola = 0.35f + 0.65f * Mathf.Pow(Mathf.Sin(Mathf.PI * t * 2f) * 0.5f + 0.5f, 2f);
            float ruido = (float)(r.NextDouble() * 2 - 1);
            lp += (ruido - lp) * 0.05f;
            data[i] = lp * ola * 0.9f;
        }
        var clip = AudioClip.Create("olas", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
