using UnityEditor;
using UnityEngine;

namespace Brickora.Editor
{
    // Short sounds must start at once; music tracks stay compressed in memory.
    sealed class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith("Assets/Brickora/Resources/Audio/"))return;
            var importer=(AudioImporter)assetImporter;var settings=importer.defaultSampleSettings;
            bool track=System.IO.Path.GetFileName(assetPath).StartsWith("Music");
            settings.loadType=track?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=track?AudioCompressionFormat.Vorbis:AudioCompressionFormat.ADPCM;
            settings.quality=.45f;settings.preloadAudioData=true;importer.defaultSampleSettings=settings;
        }
    }
}
