using UnityEditor;
using UnityEngine;

namespace Duskline.Setup
{
    /// How the game's files are imported. The shaders expect numbers, not colours, in the _orm, _normal, _day and _lamp
    /// textures, so those must not be converted, and the normals are unpacked by our own shader, not Unity's.
    public class ImportRules : AssetPostprocessor
    {
        const string Root = "Assets/Duskline/Resources/";
        public override uint GetVersion() => 3;

        void OnPreprocessTexture() { if (assetPath.StartsWith(Root)) Texture((TextureImporter)assetImporter, assetPath); }
        void OnPreprocessAudio() { if (assetPath.StartsWith(Root)) Audio((AudioImporter)assetImporter, assetPath); }

        static bool Numbers(string path) => path.Contains("_orm") || path.Contains("_normal") || path.Contains("_day") || path.Contains("_lamp") || path.Contains("/UI/");

        static void Texture(TextureImporter t, string path)
        {
            bool letters = path.Contains("/UI/"), light = path.Contains("_day") || path.Contains("_lamp"), home = path.Contains("/home_");
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = !Numbers(path);
            t.alphaSource = TextureImporterAlphaSource.None;
            t.mipmapEnabled = !letters;
            t.wrapMode = letters || home ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.filterMode = letters ? FilterMode.Bilinear : FilterMode.Trilinear;
            t.anisoLevel = letters ? 0 : 4;
            t.maxTextureSize = 4096;
            t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = letters ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = 4096,
                format = letters ? TextureImporterFormat.RGBA32 : light || path.Contains("_normal") ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6,
            });
        }

        static void Audio(AudioImporter a, string path)
        {
            AudioImporterSampleSettings s = a.defaultSampleSettings;
            if (path.Contains("/music_")) { s.loadType = AudioClipLoadType.CompressedInMemory; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f; }
            else { s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.ADPCM; }     // ready at once, and loops stay seamless
            a.defaultSampleSettings = s;
        }

        /// Catches files that came in before these rules were compiled.
        public static void Check()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter t && (t.sRGBTexture == Numbers(path) || t.textureType != TextureImporterType.Default || !t.GetPlatformTextureSettings("Android").overridden)) t.SaveAndReimport();
            }
        }
    }
}
