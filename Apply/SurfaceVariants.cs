using System;
using System.Collections.Generic;
using AnimUV_Plus.Components;
using UnityEngine;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using static AnimUV_Plus.Systems.EditorTargetSelection;
using static AnimUV_Plus.Systems.RenderState;

namespace AnimUV_Plus.Systems
{
    internal sealed class SurfaceVariants
    {
        private readonly Dictionary<RenderPrefab, Dictionary<int, SurfaceAsset>> m_Originals =
            new Dictionary<RenderPrefab, Dictionary<int, SurfaceAsset>>();

        internal void RestoreOriginals(PrefabSystem prefabSystem)
        {
            foreach (KeyValuePair<RenderPrefab, Dictionary<int, SurfaceAsset>> entry in m_Originals)
            {
                RenderPrefab renderPrefab = entry.Key;
                Dictionary<int, SurfaceAsset> originalSurfaces = entry.Value;
                if (renderPrefab == null)
                {
                    continue;
                }

                foreach (KeyValuePair<int, SurfaceAsset> slotEntry in originalSurfaces)
                {
                    int materialSlot = slotEntry.Key;
                    SurfaceAsset originalSurface = slotEntry.Value;
                    if (originalSurface == null || renderPrefab.materialCount <= materialSlot)
                    {
                        continue;
                    }

                    if (renderPrefab.GetSurfaceAsset(materialSlot) != originalSurface)
                    {
                        renderPrefab.SetSurfaceAsset(materialSlot, originalSurface);
                        prefabSystem?.UpdatePrefab(renderPrefab);
                    }
                }
            }

            m_Originals.Clear();
        }

        internal SurfaceAsset GetSource(RenderPrefab prefab, int slot)
        {
            if (m_Originals.TryGetValue(prefab, out var slots) && slots.TryGetValue(slot, out var original))
                return original;
            return prefab.GetSurfaceAsset(slot);
        }

        internal Action CaptureOriginals(RenderPrefab prefab)
        {
            bool existed = m_Originals.TryGetValue(prefab, out var original);
            var snapshot = existed ? new Dictionary<int, SurfaceAsset>(original) : null;
            return () =>
            {
                if (existed) m_Originals[prefab] = snapshot;
                else m_Originals.Remove(prefab);
            };
        }

        internal void Forget(RenderPrefab prefab)
        {
            m_Originals.Remove(prefab);
        }

        internal static uint StableHash32(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                for (int i = 0; i < (value?.Length ?? 0); i++)
                {
                    hash ^= value[i];
                    hash *= 16777619;
                }
                return hash;
            }
        }

        private static string SanitizeAssetName(string value)
        {
            if (value == null)
            {
                return "asset";
            }

            char[] characters = value.ToCharArray();
            for (int i = 0; i < characters.Length; i++)
            {
                char character = characters[i];
                if (!char.IsLetterOrDigit(character) && character != '-' && character != '_')
                {
                    characters[i] = '_';
                }
            }
            return new string(characters).Trim('_');
        }

        internal static string BuildAssetName(string prefix, string suffix, int maximumLength)
        {
            string safePrefix = SanitizeAssetName(prefix);
            if (safePrefix.Length == 0) safePrefix = "asset";
            int prefixLength = Math.Max(1, maximumLength - suffix.Length);
            if (safePrefix.Length > prefixLength)
            {
                safePrefix = safePrefix.Substring(0, prefixLength);
            }

            string name = safePrefix + suffix;
            return name.Length <= maximumLength ? name : name.Substring(0, maximumLength);
        }

        internal static bool TryRestoreVariant(
            List<RenderPrefab> renderPrefabs,
            Material bundledMaterial,
            bool transparent,
            ApplyTransaction transaction)
        {
            int materialHash = AssetDatabase.global.resources.materialLibrary.GetMaterialHash(bundledMaterial);
            if (materialHash < 0)
            {
                return false;
            }

            var recordedSurfaces = new List<(RenderPrefab prefab, int slot, SurfaceAsset surface)>();
            foreach (RenderPrefab renderPrefab in renderPrefabs)
            {
                if (!renderPrefab.TryGet(out AnimUVSurfaceOwnership ownership) ||
                    ownership.version != AnimUVSurfaceOwnership.kCurrentVersion ||
                    renderPrefab.materialCount <= 0)
                {
                    return false;
                }

                for (int materialSlot = 0; materialSlot < renderPrefab.materialCount; materialSlot++)
                {
                    AnimUVSurfaceOwnership.Slot ownershipSlot = ownership.FindSlot(materialSlot);
                    AssetReference<SurfaceAsset> reference = transparent
                        ? ownershipSlot?.transparentSurface
                        : ownershipSlot?.opaqueSurface;
                    SurfaceAsset surface = reference;
                    if (!VTSurfaces.IsRecordedSurfaceValid(surface, materialHash, bundledMaterial))
                    {
                        return false;
                    }
                    recordedSurfaces.Add((renderPrefab, materialSlot, surface));
                }
            }

            foreach (var (prefab, slot, surface) in recordedSurfaces)
            {
                transaction.ReplaceSurface(prefab, slot, () => surface);
            }

            return true;
        }

        internal static void RecordVariant(
            List<RenderPrefab> renderPrefabs,
            bool transparent,
            ApplyTransaction transaction)
        {
            foreach (RenderPrefab renderPrefab in renderPrefabs)
            {
                transaction.RecordSurfaceOwnership(renderPrefab);
                AnimUVSurfaceOwnership ownership =
                    renderPrefab.AddOrGetComponent<AnimUVSurfaceOwnership>();
                ownership.version = AnimUVSurfaceOwnership.kCurrentVersion;
                for (int materialSlot = 0; materialSlot < renderPrefab.materialCount; materialSlot++)
                {
                    SurfaceAsset surface = renderPrefab.GetSurfaceAsset(materialSlot);
                    if (surface == null)
                    {
                        continue;
                    }

                    AnimUVSurfaceOwnership.Slot ownershipSlot =
                        ownership.GetOrCreateSlot(materialSlot);
                    AssetReference<SurfaceAsset> reference =
                        new AssetReference<SurfaceAsset>(surface.id);
                    if (transparent)
                    {
                        ownershipSlot.transparentSurface = reference;
                    }
                    else
                    {
                        ownershipSlot.opaqueSurface = reference;
                    }
                }
            }
        }

        internal void ApplyToPrefab(
            RenderPrefab renderPrefab,
            Material bundledMaterial,
            AnimationSettings animationSettings,
            bool transparent,
            List<SurfaceAsset> appliedSurfaces,
            ApplyTransaction transaction)
        {
            if (renderPrefab.materialCount <= 0)
            {
                throw new InvalidOperationException(
                    $"AnimUV+ cannot update '{renderPrefab.name}': no material slots.");
            }

            transaction.RecordPrefabState(renderPrefab, this);
            int slotCount = renderPrefab.materialCount;
            if (!m_Originals.TryGetValue(renderPrefab, out var originals))
            {
                originals = new Dictionary<int, SurfaceAsset>();
                m_Originals.Add(renderPrefab, originals);
            }

            for (int materialSlot = 0; materialSlot < slotCount; materialSlot++)
            {
                SurfaceAsset sourceSurface = GetSource(renderPrefab, materialSlot);
                if (sourceSurface == null)
                {
                    throw new InvalidOperationException(
                        $"AnimUV+ cannot update '{renderPrefab.name}': slot {materialSlot} has no source surface.");
                }

                originals[materialSlot] = sourceSurface;
            }

            for (int materialSlot = 0; materialSlot < slotCount; materialSlot++)
            {
                SurfaceAsset sourceSurface = originals[materialSlot];
                SurfaceAsset surface = transaction.ReplaceSurface(
                    renderPrefab, materialSlot,
                    () => CreateVariantSurface(renderPrefab, sourceSurface, bundledMaterial,
                        materialSlot, animationSettings, transparent, transaction));
                appliedSurfaces.Add(surface);
            }
        }

        private static SurfaceAsset CreateVariantSurface(
            RenderPrefab renderPrefab,
            SurfaceAsset sourceSurface,
            Material bundledMaterial,
            int materialSlot,
            AnimationSettings animationSettings,
            bool transparent,
            ApplyTransaction transaction)
        {
            SurfaceAsset surfaceAsset = VTSurfaces.CreateSurface(
                renderPrefab,
                sourceSurface,
                bundledMaterial,
                materialSlot,
                transparent,
                transaction,
                out var preservedTextures);

            animationSettings.ApplyTo(surfaceAsset);
            if (transparent)
            {
                ApplyTransparency(surfaceAsset);
            }
            else
            {
                ApplyAlphaClip(surfaceAsset);
            }
            VTSurfaces.RemoveLegacyKeywords(surfaceAsset);
            surfaceAsset.UpdateTextures(preservedTextures);

            surfaceAsset.Save(force: true, saveTextures: false);
            return surfaceAsset;
        }

        internal List<RenderPrefab> GetValidatedLodChain(MaterialTarget target)
        {
            if (target?.renderPrefab == null) throw new InvalidOperationException("AnimUV target is missing.");
            List<RenderPrefab> graph = GetLodChain(target.renderPrefab);
            foreach (RenderPrefab prefab in graph)
            {
                if (prefab.materialCount <= 0)
                    throw new InvalidOperationException("AnimUV requires material slots in every LOD.");
                for (int slot = 0; slot < prefab.materialCount; slot++)
                {
                    SurfaceAsset surface = GetSource(prefab, slot);
                    if (surface == null)
                        throw new InvalidOperationException($"AnimUV requires a complete graph: '{prefab.name}' slot {slot} has no source surface.");
                }
            }
            return graph;
        }

        internal static bool CachedMaterialsMatch(List<RenderPrefab> renderPrefabs, Material template)
        {
            foreach (RenderPrefab prefab in renderPrefabs)
                for (int slot = 0; slot < prefab.materialCount; slot++)
                    if (!RenderState.IsCachedShaderCompatible(prefab.GetSurfaceAsset(slot), template)) return false;
            return true;
        }
    }
}
