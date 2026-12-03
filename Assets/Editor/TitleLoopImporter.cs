using UnityEditor;
using UnityEngine;

// Los cuadros de la pantalla de inicio (Assets/Resources/TitleLoop) se importan
// comprimidos (DXT1), sin mipmaps y a su tamaño real (1280x720) para que pesen poco.
public class TitleLoopImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("Resources/TitleLoop/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Default;
        ti.mipmapEnabled = false;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.alphaSource = TextureImporterAlphaSource.None;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Bilinear;
        ti.sRGBTexture = true;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.Compressed;
        var pc = ti.GetPlatformTextureSettings("Standalone");
        pc.overridden = true;
        pc.maxTextureSize = 2048;
        pc.format = TextureImporterFormat.DXT1;
        ti.SetPlatformTextureSettings(pc);
    }
}
