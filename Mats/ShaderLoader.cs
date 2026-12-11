using System;
using System.IO;
using AnimUV_Plus.Systems;
using UnityEngine;

namespace AnimUV_Plus
{
    internal static class ShaderLoader
    {
        private const string kBundleName = "animuvplus_shaders";
        private const string kOpaqueShader = "Shader Graphs/animUVPlus";
        private const string kTransparentShader = "Shader Graphs/animUVPlusTransparent_VT";
        private const string kOpaqueMaterialFile = "animUVPlus_mat.mat";
        private const string kTransparentMaterialFile = "animUVPlusTransparent_mat_VT.mat";
        private static string s_ModPath;
        public static AssetBundle LoadedBundle { get; private set; }
        public static Material OpaqueTemplate { get; private set; }
        public static Material TransparentTemplate { get; private set; }

        public static bool TryGetOpaqueTemplate(out Material material)
        {
            if (OpaqueTemplate == null)
                Load(s_ModPath);

            material = OpaqueTemplate;
            return PrepareTemplate(material, transparent: false);
        }

        public static bool TryGetTransparentTemplate(out Material material)
        {
            if (TransparentTemplate == null)
                Load(s_ModPath);

            material = TransparentTemplate;
            return PrepareTemplate(material, transparent: true);
        }

        public static void Load(string executableAssetPath)
        {
            s_ModPath = executableAssetPath;

            try
            {
                if (LoadedBundle == null)
                {
                    string modPath = string.IsNullOrWhiteSpace(executableAssetPath)
                        ? typeof(ShaderLoader).Assembly.Location
                        : executableAssetPath;
                    string modDirectory = Directory.Exists(modPath) ? modPath : Path.GetDirectoryName(modPath);
                    string bundlePath = Path.Combine(modDirectory, kBundleName);
                    if (!File.Exists(bundlePath))
                        throw new FileNotFoundException("Shader bundle missing.", bundlePath);

                    LoadedBundle = AssetBundle.LoadFromFile(bundlePath);
                    if (LoadedBundle == null)
                        throw new InvalidOperationException();
                }

                LoadTemplates(LoadedBundle);
            }
            catch (Exception exception)
            {
                AnimUVPlusMod.log.Error($"AnimUV+ shader bundle failed to load; '{kBundleName}' may be missing or corrupted: {exception}");
            }
        }

        private static void LoadTemplates(AssetBundle bundle)
        {
            string[] assetNames = bundle.GetAllAssetNames();

            string opaqueName = FindAssetName(assetNames, kOpaqueMaterialFile);
            string transparentName = FindAssetName(assetNames, kTransparentMaterialFile);

            if (opaqueName != null)
            {
                // Retain templates that may already be registered or used by live entities.
                if (OpaqueTemplate == null)
                    OpaqueTemplate = bundle.LoadAsset<Material>(opaqueName);
                PrepareTemplate(OpaqueTemplate, transparent: false);
            }

            if (transparentName != null)
            {
                if (TransparentTemplate == null)
                    TransparentTemplate = bundle.LoadAsset<Material>(transparentName);
                PrepareTemplate(TransparentTemplate, transparent: true);
            }
        }

        private static bool PrepareTemplate(Material material, bool transparent)
        {
            if (!transparent)
                return ShaderRegistry.EnsureRegistered(material, kOpaqueShader, "opaque");

            if (material != null)
                RenderState.ApplyTransparency(material);
            return ShaderRegistry.EnsureRegistered(material, kTransparentShader, "transparent");
        }

        private static string FindAssetName(string[] names, string fileName) =>
            Array.FindLast(names, name => name?.EndsWith(fileName, StringComparison.OrdinalIgnoreCase) == true);
    }
}
