// Ajustes de importación del audio de Epidemic Sound (Assets/Resources/Audio).
// Música, olas y protesta: en streaming (son largos). Efectos cortos: descomprimidos al cargar,
// para que Sfx.cs pueda leer las muestras y empezar justo donde arranca el sonido.
using UnityEditor;
using UnityEngine;

public class AudioImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Replace('\\', '/').Contains("Resources/Audio/")) return;
        var imp = (AudioImporter)assetImporter;
        string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        bool largo = n == "musica" || n == "olas" || n == "protesta";
        var s = imp.defaultSampleSettings;
        s.loadType = largo ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.6f;
        imp.defaultSampleSettings = s;
        imp.forceToMono = !largo;
        imp.loadInBackground = largo;
    }
}
