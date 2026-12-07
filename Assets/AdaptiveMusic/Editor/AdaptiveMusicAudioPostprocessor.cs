using UnityEditor;
using UnityEngine;

namespace AdaptiveMusic.EditorTools
{
    /// <summary>
    /// Assets/AdaptiveMusic/Audio klasörüne ilk kez gelen seslere müzik için uygun
    /// import ayarlarını verir: "Decompress On Load" + PCM.
    /// Böylece PlayScheduled ile zamanlanan başlatmalar ve döngüler örnek-doğruluğunda olur.
    /// </summary>
    class AdaptiveMusicAudioPostprocessor : AssetPostprocessor
    {
        public const string AudioFolder = "Assets/AdaptiveMusic/Audio/";

        void OnPreprocessAudio()
        {
            string p = assetPath.Replace('\\', '/');
            if (!p.StartsWith(AudioFolder)) return;

            var importer = (AudioImporter)assetImporter;
            if (!importer.importSettingsMissing) return; // kullanıcının sonradan yaptığı ayarları ezme
            Apply(importer);
        }

        public static bool Apply(AudioImporter importer)
        {
            var s = importer.defaultSampleSettings;
            bool changed = s.loadType != AudioClipLoadType.DecompressOnLoad
                           || s.compressionFormat != AudioCompressionFormat.PCM
                           || importer.loadInBackground;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = s;
            importer.loadInBackground = false;
            return changed;
        }
    }
}
