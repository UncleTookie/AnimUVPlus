using System.Collections.Generic;
using System;
using System.Linq;
using System.Reflection;
using Colossal.AssetPipeline.Diagnostic;
using Colossal.IO.AssetDatabase;
using Colossal.IO.AssetDatabase.VirtualTexturing;
using Colossal.Rendering;
using Game.AssetPipeline;
using Game.Prefabs;
using Game.Rendering;
using UnityEngine;

namespace AnimUV_Plus.Systems
{
    internal static class VTSurfaces
    {
        private const int kNameLimit = 72;
        private const string kLegacyKeywordPrefix = "ANIMUV_MATERIAL_KEY_";

        private static readonly PropertyInfo s_IsDirtyProperty =
            typeof(AssetData).GetProperty("isDirty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        internal static void Convert(
            List<SurfaceAsset> surfacesToConvert,
            string variantLabel)
        {
            const int tileSize = 512;
            const int midMipsCount = 0;
            const int mipBias = 0;

            List<SurfaceAsset> allUserSurfaces = AssetDatabase.user
                .GetAssets(default(SearchFilter<SurfaceAsset>))
                .ToList();
            for (int i = 0; i < surfacesToConvert.Count; i++)
            {
                if (!allUserSurfaces.Contains(surfacesToConvert[i]))
                {
                    allUserSurfaces.Add(surfacesToConvert[i]);
                }
            }

            foreach (SurfaceAsset surface in surfacesToConvert)
            {
                List<SurfaceAsset> batch = new List<SurfaceAsset> { surface };
                var references = AssetImportPipeline.GetTextureReferenceCount(batch, out _);
                if (references.Any(entry => entry.Value.Count > 1))
                {
                    throw new InvalidOperationException(
                        $"Cannot safely convert '{surface.name}' to VT because one texture is bound to multiple properties.");
                }
            }

            Report report = new Report();
            using (Report.ImportStep step = report.AddImportStep($"AnimUV+ {variantLabel} VT conversion"))
            {
                // CS2 writes shared texture references to a source-named VTTexture.
                // A single-surface batch keeps the generated files scoped to the new variant.
                foreach (SurfaceAsset surface in surfacesToConvert)
                {
                    SurfaceAsset[] batch = { surface };
                    AssetImportPipeline.ConvertSurfacesToVT(
                        batch,
                        batch,
                        writeVTSettings: false,
                        tileSize,
                        midMipsCount,
                        mipBias,
                        force: true,
                        step);
                }
            }

            AssetImportPipeline.BuildMidMipsCache(
                allUserSurfaces,
                tileSize,
                midMipsCount,
                AssetDatabase.user);

            ValidateConversion(surfacesToConvert);
        }

        private static void ValidateConversion(List<SurfaceAsset> surfacesToConvert)
        {
            for (int i = 0; i < surfacesToConvert.Count; i++)
            {
                SurfaceAsset surface = surfacesToConvert[i];
                if (!IsTwoStackVT(surface, out _))
                {
                    throw new InvalidOperationException($"VT conversion did not produce a two-stack surface for '{surface.name}'.");
                }
            }
        }

        internal static bool IsTwoStackVT(SurfaceAsset surface, out int materialHash)
        {
            materialHash = -1;
            if (surface == null || !surface.IsVTMaterialFromHeader())
            {
                return false;
            }

            try
            {
                surface.LoadProperties(useVT: false);
                if (!surface.isVTMaterial || surface.stackCount != 2)
                {
                    return false;
                }

                materialHash = surface.materialTemplateHash;
                return true;
            }
            finally
            {
                surface.UnloadProperties();
            }
        }

        internal static void Reapply(
            List<RenderPrefab> renderPrefabs,
            Material bundledMaterial,
            List<AnimationSettings> lodSettings,
            bool transparent,
            ApplyTransaction transaction)
        {
            if (s_IsDirtyProperty?.SetMethod == null)
            {
                throw new MissingMemberException(
                    "AnimUV+ cannot safely persist VT reapply settings because AssetData.isDirty could not be resolved.");
            }

            int expectedHash =
                AssetDatabase.global.resources.materialLibrary.GetMaterialHash(bundledMaterial);
            if (expectedHash < 0)
            {
                throw new InvalidOperationException(
                    "AnimUV+ cannot reapply VT settings because the bundled material is not registered.");
            }

            var surfaceSettings = new Dictionary<SurfaceAsset, AnimationSettings>();
            for (int renderIndex = 0; renderIndex < renderPrefabs.Count; renderIndex++)
            {
                RenderPrefab prefab = renderPrefabs[renderIndex];
                AnimationSettings settings = lodSettings[renderIndex];
                for (int slot = 0; slot < prefab.materialCount; slot++)
                {
                    SurfaceAsset surface = prefab.GetSurfaceAsset(slot);
                    if (!IsTwoStackVT(surface, out int hash) || hash != expectedHash)
                    {
                        string variant = transparent ? "transparent " : string.Empty;
                        throw new InvalidOperationException(
                            $"AnimUV+ {variant}reapply requires a two-stack VT surface with template hash " +
                            $"{expectedHash} at '{prefab.name}', slot {slot}. Found hash {hash}.");
                    }

                    if (surfaceSettings.TryGetValue(surface, out AnimationSettings previous) && !previous.Equals(settings))
                    {
                        throw new InvalidOperationException("A shared AnimUV surface has conflicting LOD settings.");
                    }

                    surfaceSettings[surface] = settings;
                }
            }

            foreach (var entry in surfaceSettings)
            {
                transaction.RecordSurfaceData(entry.Key, SaveSurfaceData);
                try
                {
                    entry.Key.LoadProperties(useVT: false);
                    entry.Value.ApplyTo(entry.Key);
                    SaveSurfaceData(entry.Key);
                }
                finally
                {
                    entry.Key.UnloadProperties();
                }
            }
        }

        internal static bool HasMatchingSurface(
            List<RenderPrefab> renderPrefabs,
            Material bundledMaterial)
        {
            int expectedHash = bundledMaterial == null
                ? -1
                : AssetDatabase.global.resources.materialLibrary.GetMaterialHash(bundledMaterial);
            if (expectedHash >= 0 && renderPrefabs != null)
            {
                for (int renderIndex = 0; renderIndex < renderPrefabs.Count; renderIndex++)
                {
                    RenderPrefab renderPrefab = renderPrefabs[renderIndex];
                    if (renderPrefab == null)
                    {
                        continue;
                    }

                    for (int materialSlot = 0; materialSlot < renderPrefab.materialCount; materialSlot++)
                    {
                        SurfaceAsset surface = renderPrefab.GetSurfaceAsset(materialSlot);
                        if (IsTwoStackVT(surface, out int hash) && hash == expectedHash)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static void SaveSurfaceData(SurfaceAsset surface)
        {
            surface.SaveData(force: true);
            s_IsDirtyProperty.SetValue(surface, false);
        }

        internal static void RemoveLegacyKeywords(SurfaceAsset surfaceAsset)
        {
            HashSet<string> keywords = new HashSet<string>(surfaceAsset.keywords);
            if (keywords.RemoveWhere(keyword => keyword != null && keyword.StartsWith(kLegacyKeywordPrefix, StringComparison.Ordinal)) > 0)
            {
                surfaceAsset.UpdateKeywords(keywords);
            }
        }

        internal static bool IsRecordedSurfaceValid(SurfaceAsset surface, int expectedHash, Material expectedTemplate)
        {
            return surface != null && surface.database != null &&
                IsTwoStackVT(surface, out int hash) && hash == expectedHash &&
                RenderState.IsCachedShaderCompatible(surface, expectedTemplate);
        }

        private static Dictionary<string, TextureAsset> GetCompatibleTextures(SurfaceAsset sourceSurface, Material targetMaterial)
        {
            Dictionary<string, TextureAsset> textures = new Dictionary<string, TextureAsset>();
            if (sourceSurface == null || targetMaterial == null)
            {
                return textures;
            }

            try
            {
                sourceSurface.LoadProperties(useVT: true);
                foreach (KeyValuePair<string, TextureAsset> texture in sourceSurface.textures)
                {
                    if (texture.Value != null && targetMaterial.HasProperty(texture.Key))
                    {
                        textures[texture.Key] = texture.Value;
                    }
                }
            }
            finally
            {
                sourceSurface.UnloadProperties();
            }

            return textures;
        }

        internal static SurfaceAsset CreateSurface(
            RenderPrefab renderPrefab,
            SurfaceAsset sourceSurface,
            Material bundledMaterial,
            int materialSlot,
            bool transparent,
            ApplyTransaction transaction,
            out Dictionary<string, TextureAsset> preservedTextures)
        {
            string baseName = string.IsNullOrWhiteSpace(renderPrefab.name) ? "RenderPrefab" : renderPrefab.name;
            string compactIdentity =
                $"{SurfaceVariants.StableHash32((renderPrefab.asset?.id.guid.ToString() ?? baseName) + ":" + materialSlot):x8}";
            string variantPart = transparent ? "T" : "O";
            string assetSuffix =
                $"_AUVP_{variantPart}{materialSlot}_{compactIdentity}_{DateTime.Now:yyyyMMddHHmmssfff}";
            string assetName = SurfaceVariants.BuildAssetName(
                baseName,
                assetSuffix,
                kNameLimit);
            string subPath =
                renderPrefab.asset?.subPath ??
                sourceSurface?.subPath ??
                $"StreamingData~/AnimUVPlus/{compactIdentity}";
            preservedTextures = GetCompatibleTextures(sourceSurface, bundledMaterial);
            if (preservedTextures.Count == 0)
            {
                throw new InvalidOperationException(
                    $"AnimUV+ {(transparent ? "transparent" : "opaque")} VT: refusing to create or convert slot {materialSlot} on '{baseName}' " +
                    "because no compatible source textures were found.");
            }

            SurfaceAsset surfaceAsset =
                AssetDatabase.user.AddAsset<SurfaceAsset>(AssetDataPath.Create(subPath, assetName));
            transaction.RecordCreatedSurface(surfaceAsset);
            Material materialCopy = new Material(bundledMaterial);
            try
            {
                materialCopy.name = assetName + "_Material";
                surfaceAsset.SetData(materialCopy);
                return surfaceAsset;
            }
            finally
            {
                // SetData takes ownership before synchronizing properties, which may throw.
                if (!surfaceAsset.isObjectLoaded)
                    UnityEngine.Object.Destroy(materialCopy);
            }
        }
    }
}
