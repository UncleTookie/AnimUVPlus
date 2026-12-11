using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using Unity.Entities;
using UnityEngine;
using static AnimUV_Plus.Systems.EditorTargetSelection;
using static AnimUV_Plus.Systems.RenderState;

namespace AnimUV_Plus.Systems
{
    internal sealed class ShaderApplication
    {
        private readonly PrefabSystem m_PrefabSystem;
        private readonly Publication m_Publication;
        private readonly SurfaceVariants m_Surfaces = new SurfaceVariants();
        private readonly Action<string> m_Report;
        private Entity m_Selected;
        internal bool IsApplying { get; private set; }

        internal ShaderApplication(PrefabSystem prefabs, Publication publication, Action<string> report)
        {
            m_PrefabSystem = prefabs;
            m_Publication = publication;
            m_Report = report;
        }

        internal SurfaceAsset GetSource(RenderPrefab prefab, int slot)
        {
            return m_Surfaces.GetSource(prefab, slot);
        }

        internal void Restore() { m_Surfaces.RestoreOriginals(m_PrefabSystem); }

        internal void Apply(MaterialTarget target, AnimationSettings settings, bool transparent, Entity selected)
        {
            if (IsApplying) return;
            IsApplying = true;
            m_Selected = selected;
            var transaction = new ApplyTransaction();
            try
            {
                m_Publication.BeginApply();
                m_Report(AnimUVEditorSystem.StatusReady);
                Material template;
                bool loaded = transparent
                    ? ShaderLoader.TryGetTransparentTemplate(out template)
                    : ShaderLoader.TryGetOpaqueTemplate(out template);
                if (!loaded)
                    throw new InvalidOperationException("Bundled AnimUV material was not loaded.");
                ApplyToTarget(target, template, settings.Normalize(), transparent, transaction);
            }
            catch (Exception exception)
            {
                AnimUVPlusMod.log.Error(exception);
                m_Report(AnimUVEditorSystem.StatusFailed);
            }
            finally
            {
                try
                {
                    if (!transaction.Committed)
                    {
                        transaction.Rollback(target, m_Surfaces, m_PrefabSystem, m_Selected);
                    }
                }
                finally { IsApplying = false; }
            }
        }

        private void ApplyToTarget(
            MaterialTarget target,
            Material bundledMaterial,
            AnimationSettings animationSettings,
            bool transparent,
            ApplyTransaction transaction)
        {
            string variantLabel = transparent ? "transparent AnimUVPlus shader" : "AnimUVPlus shader";
            List<RenderPrefab> renderPrefabs = m_Surfaces.GetValidatedLodChain(target);
            bool ownsTargetGraph =
                !IsBuildingTarget(target.parentPrefab) ||
                BuildingPrefabOwnership.TryReuse(target, renderPrefabs);

            if (ownsTargetGraph && SurfaceVariants.CachedMaterialsMatch(renderPrefabs, bundledMaterial) &&
                VTSurfaces.HasMatchingSurface(
                    renderPrefabs, bundledMaterial))
            {
                SurfaceVariants.RecordVariant(
                    renderPrefabs, transparent, transaction);
                Reapply(target, renderPrefabs, bundledMaterial, animationSettings, transparent, transaction, settingsOnly: true);
                return;
            }
            if (ownsTargetGraph && SurfaceVariants.TryRestoreVariant(
                renderPrefabs, bundledMaterial, transparent, transaction))
            {
                Reapply(target, renderPrefabs, bundledMaterial, animationSettings, transparent, transaction, settingsOnly: false);
                return;
            }

            if (!ownsTargetGraph)
            {
                BuildingPrefabOwnership.TakeOwnership(
                    target, renderPrefabs, transaction, m_PrefabSystem, m_Selected);
                renderPrefabs = GetLodChain(target.renderPrefab);
            }

            RenderPrefab renderPrefab = target.renderPrefab;

            var emissiveSlots = new HashSet<int>();
            CollectEmissiveSlots(renderPrefab, emissiveSlots);
            List<SurfaceAsset> surfacesToConvert = new List<SurfaceAsset>();
            List<AnimationSettings> lodSettings = BuildLodSettings(renderPrefabs, animationSettings);
            for (int lodIndex = 0; lodIndex < renderPrefabs.Count; lodIndex++)
            {
                RenderPrefab lodPrefab = renderPrefabs[lodIndex];

                m_Surfaces.ApplyToPrefab(
                    lodPrefab,
                    bundledMaterial,
                    lodSettings[lodIndex],
                    transparent,
                    surfacesToConvert,
                    transaction);
            }

            transaction.RecordEmissiveState(renderPrefab);
            EnsureEmissiveLights(renderPrefab, emissiveSlots);
            for (int lodIndex = 0; lodIndex < renderPrefabs.Count; lodIndex++)
            {
                ApplySingleLightOffsets(renderPrefabs[lodIndex], renderPrefab);
            }
            VTSurfaces.Convert(surfacesToConvert, variantLabel);
            SurfaceVariants.RecordVariant(renderPrefabs, transparent, transaction);
            foreach (RenderPrefab appliedPrefab in renderPrefabs) appliedPrefab.manualVTRequired = true;
            MarkAssetsDirty(target, renderPrefabs);
            transaction.Commit();
            m_Publication.Publish(target, bundledMaterial, lodSettings,
                transparent, m_Selected, settingsOnly: false, loadMissingMaterials: false);
        }

        private void Reapply(MaterialTarget target, List<RenderPrefab> renderPrefabs, Material bundledMaterial,
            AnimationSettings animationSettings, bool transparent, ApplyTransaction transaction, bool settingsOnly)
        {
            List<AnimationSettings> lodSettings = BuildLodSettings(renderPrefabs, animationSettings);
            VTSurfaces.Reapply(
                renderPrefabs, bundledMaterial, lodSettings, transparent, transaction);

            MarkAssetsDirty(target, renderPrefabs);
            transaction.Commit();
            m_Publication.Publish(target, bundledMaterial,
                lodSettings, transparent, m_Selected, settingsOnly, loadMissingMaterials: true);
        }

        private static void MarkAssetsDirty(
            MaterialTarget target, List<RenderPrefab> renderPrefabs)
        {
            foreach (PrefabBase prefab in renderPrefabs.Append<PrefabBase>(target.parentPrefab).Distinct())
            {
                if (prefab == null || prefab.asset == null || prefab.isReadOnly)
                    continue;

                prefab.isDirty = true;
                prefab.asset.MarkDirty();
            }
        }

        private static List<AnimationSettings> BuildLodSettings(
            List<RenderPrefab> renderPrefabs,
            AnimationSettings animationSettings)
        {
            List<AnimationSettings> result = new List<AnimationSettings>(renderPrefabs.Count);
            for (int i = 0; i < renderPrefabs.Count; i++)
            {
                result.Add(animationSettings.ForLod(GetLodLevel(renderPrefabs[i], i)));
            }

            return result;
        }

        private static int GetLodLevel(RenderPrefab renderPrefab, int fallbackLevel)
        {
            string prefabName = renderPrefab?.name;
            if (string.IsNullOrEmpty(prefabName))
            {
                return fallbackLevel;
            }

            int markerIndex = prefabName.LastIndexOf("_LOD", StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
            {
                return fallbackLevel;
            }

            int digitStart = markerIndex + 4;
            int digitEnd = digitStart;
            while (digitEnd < prefabName.Length && char.IsDigit(prefabName[digitEnd]))
            {
                digitEnd++;
            }

            if (digitEnd > digitStart && int.TryParse(prefabName.Substring(digitStart, digitEnd - digitStart), out int lodLevel))
            {
                return lodLevel;
            }

            return fallbackLevel;
        }

        private static void CollectEmissiveSlots(RenderPrefab renderPrefab, HashSet<int> emissiveSlots)
        {
            for (int materialSlot = 0; materialSlot < renderPrefab.materialCount; materialSlot++)
            {
                if (HasEmissiveMap(renderPrefab.GetSurfaceAsset(materialSlot)))
                {
                    emissiveSlots.Add(materialSlot);
                }
            }
        }

        private static void EnsureEmissiveLights(RenderPrefab renderPrefab, HashSet<int> emissiveSlots)
        {
            if (renderPrefab == null)
            {
                return;
            }

            CollectEmissiveSlots(renderPrefab, emissiveSlots);
            if (emissiveSlots.Count == 0)
            {
                return;
            }

            EmissiveProperties emissiveProperties = renderPrefab.AddOrGetComponent<EmissiveProperties>();
            emissiveProperties.active = true;
            if (emissiveProperties.m_SingleLights == null)
            {
                emissiveProperties.m_SingleLights = new List<EmissiveProperties.SingleLightMapping>();
            }

            foreach (int materialSlot in emissiveSlots)
            {
                if (emissiveProperties.m_SingleLights.Any(mapping => mapping != null && mapping.materialId == materialSlot))
                {
                    continue;
                }

                emissiveProperties.m_SingleLights.Add(new EmissiveProperties.SingleLightMapping
                {
                    materialId = materialSlot,
                    purpose = EmissiveProperties.Purpose.DecorativeLight,
                    color = Color.white,
                    colorOff = Color.black,
                    intensity = 5f,
                    responseTime = 0.1f,
                    animationIndex = -1
                });
            }

            renderPrefab.isDirty = true;
        }

        private static void ApplySingleLightOffsets(RenderPrefab renderPrefab, RenderPrefab lightOwner)
        {
            if (renderPrefab == null || lightOwner == null || !lightOwner.TryGet<EmissiveProperties>(out EmissiveProperties emissiveProperties) || emissiveProperties == null || !emissiveProperties.hasAnyLights)
            {
                return;
            }

            for (int materialSlot = 0; materialSlot < renderPrefab.materialCount; materialSlot++)
            {
                SurfaceAsset surfaceAsset = renderPrefab.GetSurfaceAsset(materialSlot);
                if (surfaceAsset == null)
                {
                    continue;
                }

                try
                {
                    surfaceAsset.LoadProperties(useVT: true);
                    int singleLightOffset = emissiveProperties.GetSingleLightOffset(materialSlot);
                    if (singleLightOffset <= 0)
                    {
                        continue;
                    }

                    Dictionary<string, float> floats = new Dictionary<string, float>(surfaceAsset.floats);
                    floats["colossal_SingleLightsOffset"] = singleLightOffset;
                    if (floats.ContainsKey("_colossal_SingleLightsOffset"))
                    {
                        floats["_colossal_SingleLightsOffset"] = singleLightOffset;
                    }

                    surfaceAsset.UpdateFloats(floats);
                    surfaceAsset.Save(force: true, saveTextures: false);
                }
                finally
                {
                    surfaceAsset.UnloadProperties();
                }
            }
        }

        private static bool HasEmissiveMap(SurfaceAsset surfaceAsset)
        {
            if (surfaceAsset == null)
            {
                return false;
            }

            try
            {
                surfaceAsset.LoadProperties(useVT: true);
                foreach (KeyValuePair<string, TextureAsset> texture in surfaceAsset.textures)
                {
                    if (texture.Value != null &&
                        !string.IsNullOrEmpty(texture.Key) &&
                        (texture.Key.StartsWith("_EmissiveColorMap", StringComparison.Ordinal) ||
                         texture.Key.StartsWith("_EmissiveIDMap", StringComparison.Ordinal)))
                    {
                        return true;
                    }
                }

                return false;
            }
            finally
            {
                surfaceAsset.UnloadProperties();
            }
        }
    }
}
