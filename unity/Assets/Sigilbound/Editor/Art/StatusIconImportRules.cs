// Import rule for the status icons (Resources/StatusIcons/): readable and uncompressed, because Client/Chips.cs bakes each
// icon with its rim into one picture (one draw call per chip, L288). 15 icons of 128 px: about 1 MB in memory.
using UnityEditor;

namespace Sigilbound.EditorTools
{
    public sealed class StatusIconImportRules : AssetPostprocessor
    {
        const int Version = 1;
        public override uint GetVersion() => Version;

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/StatusIcons/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.isReadable = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
