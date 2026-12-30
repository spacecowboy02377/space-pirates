// Run against real managed UnityEditor settings, never an AssetDatabase or native object.
using System;
using UnityEditor;
using Solar;

static class Settings {
    public static void Main() {
        foreach (string name in Finish.Surfaces)
        foreach (string suffix in new[]{"", "_M", "_N"}) {
            string file = name + suffix + ".png";
            var path = SurfaceImporter.Folder + file;
            if (!SurfaceImporter.TryGetKind(path, out var kind)) throw new Exception(path);
            var config = new TextureImporterSettings();
            var pc = new TextureImporterPlatformSettings();
            SurfaceImporter.Configure(config, pc, kind);
            if (!SurfaceImporter.Matches(config, pc, kind)) throw new Exception(path);
            Console.WriteLine(string.Join("\t", file, config.sRGBTexture, config.wrapModeU, config.wrapModeV,
                config.alphaSource, config.flipGreenChannel, config.textureType, pc.format, config.alphaIsTransparency,
                config.convertToNormalMap, config.mipMapsPreserveCoverage));
        }
    }
}
