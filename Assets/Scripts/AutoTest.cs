using System;
using System.Collections;
using System.IO;
using UnityEngine;

// Arranque + pruebas automáticas.
// - Si la escena no trae los managers, los crea (así el juego siempre funciona).
// - Si el .exe se abre con  -autotest <carpeta>  juega solo unos segundos y guarda capturas.
public class AutoTest : MonoBehaviour
{
    public static bool Activo;
    string carpeta;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        Application.targetFrameRate = 60;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap2()
    {
        if (FindAnyObjectByType<GameManager>() == null)
        {
            var go = new GameObject("GameManager");
            go.AddComponent<GameManager>();
            go.AddComponent<Sfx>();
            go.AddComponent<UIController>();
        }
        if (FindAnyObjectByType<AutoTest>() == null) new GameObject("AutoTest").AddComponent<AutoTest>();
    }

    void Awake()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-autotest") carpeta = args[i + 1];
        Activo = !string.IsNullOrEmpty(carpeta);
    }

    void Start()
    {
        if (!Activo) return;
        Directory.CreateDirectory(carpeta);
        StartCoroutine(Correr());
    }

    IEnumerator Shot(string nombre, float espera = 0.6f)
    {
        yield return new WaitForSecondsRealtime(espera);
        yield return new WaitForEndOfFrame();
        // Captura renderizando a textura (funciona aunque la ventana no se esté mostrando en pantalla)
        var cam = Camera.main;
        var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        var modos = new RenderMode[canvases.Length];
        for (int i = 0; i < canvases.Length; i++)
        {
            modos[i] = canvases[i].renderMode;
            if (canvases[i].isRootCanvas && modos[i] == RenderMode.ScreenSpaceOverlay)
            { canvases[i].renderMode = RenderMode.ScreenSpaceCamera; canvases[i].worldCamera = cam; canvases[i].planeDistance = 1f; canvases[i].sortingOrder += 1000; }
        }
        var rtex = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rtex;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rtex;
        var shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        shot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        shot.Apply();
        cam.targetTexture = null; RenderTexture.active = null; rtex.Release();
        for (int i = 0; i < canvases.Length; i++) if (canvases[i].isRootCanvas && modos[i] == RenderMode.ScreenSpaceOverlay) { canvases[i].renderMode = modos[i]; canvases[i].sortingOrder -= 1000; }
        File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), shot.EncodeToPNG());
        yield return null;
    }

    IEnumerator Correr()
    {
        var gm = GameManager.Instance;
        var ui = UIController.Instance;
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("01_menu");
        var menu = FindAnyObjectByType<MenuFondo>();
        if (menu != null)
        {
            menu.SendMessage("Seleccionar", 1); yield return Shot("01_menu_opciones", 0.5f);
            menu.SendMessage("Seleccionar", 2); yield return Shot("01_menu_salir", 0.5f);
            menu.SendMessage("Seleccionar", 0); yield return Shot("01_menu_jugar", 0.5f);
        }
        ui.AbrirOpciones(); yield return Shot("01b_opciones");
        ui.AbrirComoJugar(); yield return Shot("01c_comojugar");
        ui.Jugar();
        yield return Shot("02_intro", 1f);
        ui.SendMessage("ClicModal", true);
        yield return Shot("02b_muelle", 0.8f);
        gm.SalirAPescar();
        yield return Shot("02c_muelle_saliendo", 0.6f);
        yield return new WaitForSecondsRealtime(1.0f);
        yield return Shot("02d_muelle_regresando", 0.4f);
        yield return new WaitForSecondsRealtime(1.5f);
        if (Time.timeScale == 0f) { yield return Shot("02e_tarjeta_peces", 0.3f); ui.SendMessage("ClicModal", true); }
        gm.Depurar(1200f, 80f, 70f);
        ui.IrA(1); yield return Shot("03_proceso_sin", 0.6f);
        gm.Desviscerar(); yield return Shot("03b_desviscerando", 0.9f);
        yield return new WaitForSecondsRealtime(1.5f);
        ui.IrA(2); yield return Shot("04_patio", 0.6f);
        gm.VenderMojarra(); gm.TirarCalle();
        yield return Shot("04b_patio_flotantes", 0.4f);
        gm.Depurar(2500f, 25f, 40f);
        yield return Shot("04c_patio_sucio", 2.5f);
        gm.ComprarMaquina(); gm.LimpiarPlaya();
        gm.Depurar(gm.Dinero, 30f, 10f);
        yield return Shot("04d_boicot_y_agua", 0.5f);
        gm.Depurar(gm.Dinero, 30f, 60f);
        yield return Shot("04e_boicot", 0.5f);
        gm.DepurarVisceras(60f);
        Debug.Log($"[AutoTest] composta 1: {gm.VenderComposta().texto} | quedan {gm.Visceras:0} kg | dinero {gm.Dinero:0}");
        Debug.Log($"[AutoTest] composta 2: {gm.VenderComposta().texto}");
        Debug.Log($"[AutoTest] desgaste dias 1-5: {gm.ObtenerMultiplicadorDesgaste(1)} {gm.ObtenerMultiplicadorDesgaste(2)} {gm.ObtenerMultiplicadorDesgaste(3)} {gm.ObtenerMultiplicadorDesgaste(4)} {gm.ObtenerMultiplicadorDesgaste(5)}");
        gm.DepurarVisceras(0f);
        ui.IrA(1); yield return Shot("05_proceso_maquina", 2f);
        ui.IrA(0); yield return Shot("06_muelle_protesta", 2.5f);
        Debug.Log($"[AutoTest] agua {gm.Agua:0}% -> suciedad x{gm.MultiplicadorSuciedad} inactividad -{gm.CastigoInactividadActual:0.##}%");
        gm.Depurar(gm.Dinero, 60f, 20f);
        Debug.Log($"[AutoTest] agua {gm.Agua:0}% -> suciedad x{gm.MultiplicadorSuciedad} inactividad -{gm.CastigoInactividadActual:0.##}%");
        gm.Depurar(gm.Dinero, 60f, 70f);
        Debug.Log($"[AutoTest] agua {gm.Agua:0}% -> suciedad x{gm.MultiplicadorSuciedad}  | comunidad antes de cambiar de día: {gm.Comunidad:0}  limpió calles: {gm.LimpioCallesHoy}");
        gm.DepurarTerminarDia();
        yield return Shot("07_evento_dia", 1.2f);
        ui.SendMessage("ClicModal", true);
        yield return new WaitForSecondsRealtime(0.3f);
        Debug.Log($"[AutoTest] día {gm.Dia}: comunidad {gm.Comunidad:0}");
        yield return Shot("07b_amanecer", 0.5f);
        gm.Depurar(0f, 50f, 50f);
        yield return Shot("08_fin", 2f);
        Sfx.ExportarWav(Path.Combine(carpeta, "sonidos"));
        // ¿de verdad sale sonido? (lee lo que está mezclando el AudioListener)
        var mues = new float[1024]; AudioListener.GetOutputData(mues, 0);
        float rms = 0f; foreach (var v in mues) rms += v * v;
        foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            Debug.Log($"[AutoTest] src {(s.clip ? s.clip.name : "-")} playing={s.isPlaying} t={s.time:0.0} vol={s.volume:0.00} load={(s.clip ? s.clip.loadState.ToString() : "-")}");
        Debug.Log($"[AutoTest] rate={AudioSettings.outputSampleRate} speaker={AudioSettings.driverCapabilities} lvol={AudioListener.volume} pause={AudioListener.pause}");
        Debug.Log($"[AutoTest] listeners={FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length} salida RMS={Mathf.Sqrt(rms / mues.Length):0.0000}");
        File.WriteAllText(Path.Combine(carpeta, "ok.txt"), "ok " + DateTime.Now);
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit();
    }
}
