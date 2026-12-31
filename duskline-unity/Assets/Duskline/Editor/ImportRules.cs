using UnityEditor;
using UnityEngine;

namespace Duskline.Setup
{
    /// How the game's files are imported. The shaders expect numbers, not colours, in the _orm, _normal, _day and _lamp
    /// textures, so those must not be converted, and the normals are unpacked by our own shader, not Unity's.
    public class ImportRules : AssetPostprocessor
    {
        const string Root = "Assets/Duskline/Resources/";
        public override uint GetVersion() => 7;
        /// Strips of square pages, side by side, that become texture arrays: how many pages, or 0 for an ordinary picture.
        static int Pages(string path) => path.Contains("/surface_") ? 14 : path.Contains("/weave_") ? 3 : 0;

        void OnPreprocessTexture() { if (assetPath.StartsWith(Root)) Texture((TextureImporter)assetImporter, assetPath); }
        void OnPreprocessAudio() { if (assetPath.StartsWith(Root)) Audio((AudioImporter)assetImporter, assetPath); }

        static bool Numbers(string path) => path.Contains("_orm") || path.Contains("_normal") || path.Contains("_day") || path.Contains("_lamp") || path.Contains("/UI/");

        static void Texture(TextureImporter t, string path)
        {
            bool letters = path.Contains("/UI/"), light = path.Contains("_day") || path.Contains("_lamp"), home = path.Contains("/home_");
            t.textureType = TextureImporterType.Default;
            t.sRGBTexture = !Numbers(path);
            bool leaves = path.Contains("/leaves");
            t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false;          // alpha is data too: the lamps on the shooters, the gaps in the leaves
            t.mipMapsPreserveCoverage = leaves; t.alphaTestReferenceValue = 0.42f;
            t.mipmapEnabled = !letters;
            t.wrapMode = letters || home || leaves ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.filterMode = letters ? FilterMode.Bilinear : FilterMode.Trilinear;
            t.anisoLevel = letters ? 0 : 4;
            t.maxTextureSize = 4096;
            if (Pages(path) > 0)
            {
                var s = new TextureImporterSettings(); t.ReadTextureSettings(s);
                s.textureShape = TextureImporterShape.Texture2DArray; s.flipbookColumns = Pages(path); s.flipbookRows = 1;
                t.SetTextureSettings(s); t.maxTextureSize = 16384; t.anisoLevel = 8;
            }
            t.npotScale = TextureImporterNPOTScale.None;
            t.textureCompression = letters ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = path.Contains("/surface_") ? 16384 : 4096,
                format = letters ? TextureImporterFormat.RGBA32 : light || path.Contains("_normal") || path.Contains("/weave_") ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6,
            });
        }

        static void Audio(AudioImporter a, string path)
        {
            AudioImporterSampleSettings s = a.defaultSampleSettings;
            if (path.Contains("/OwnMusic/")) { s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.PCM; }     // cut mid-note: a codec would smear the join
            else if (path.Contains("/music_")) { s.loadType = AudioClipLoadType.CompressedInMemory; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f; }
            else { s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.ADPCM; }     // ready at once, and loops stay seamless
            a.defaultSampleSettings = s;
        }

        /// Catches files that came in before these rules were compiled.
        public static void Check()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture", new[] { Root.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter t && (t.sRGBTexture == Numbers(path) || t.alphaSource != TextureImporterAlphaSource.FromInput || t.textureType != TextureImporterType.Default || Pages(path) > 0 != (t.textureShape == TextureImporterShape.Texture2DArray) || !t.GetPlatformTextureSettings("Android").overridden)) t.SaveAndReimport();
            }
        }
    }
}
