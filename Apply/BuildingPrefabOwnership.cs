using System;
using System.Collections.Generic;
using System.Linq;
using AnimUV_Plus.Components;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using Unity.Entities;
using UnityEngine;
using static AnimUV_Plus.Systems.EditorTargetSelection;

namespace AnimUV_Plus.Systems
{
    internal static class BuildingPrefabOwnership
    {
        private const int kNameLimit = 80;

        internal static void TakeOwnership(
            MaterialTarget target,
            List<RenderPrefab> sourceGraph,
            ApplyTransaction transaction,
            PrefabSystem prefabSystem,
            Entity selectedEntity)
        {
            ObjectGeometryPrefab parentPrefab = target.parentPrefab;
            int objectMeshIndex = target.objectMeshIndex;
            if (parentPrefab.m_Meshes == null || objectMeshIndex < 0 ||
                objectMeshIndex >= parentPrefab.m_Meshes.Length ||
                parentPrefab.m_Meshes[objectMeshIndex] == null ||
                parentPrefab.m_Meshes[objectMeshIndex].m_Mesh != target.renderPrefab)
            {
                throw new InvalidOperationException(
                    $"AnimUV+ cannot establish exclusive building-child ownership for '{parentPrefab.name}': " +
                    $"mesh index {objectMeshIndex} no longer resolves to '{target.renderPrefab.name}'.");
            }

            RenderPrefab previousRoot = target.renderPrefab;

            transaction.RecordBuildingOwnership(target);

            Dictionary<RenderPrefab, RenderPrefab> duplicates =
                new Dictionary<RenderPrefab, RenderPrefab>();
            string timestamp = DateTime.Now.ToString("yyyyMMddHHmmssfff");
            string ownerId = GetOwnerId(parentPrefab, objectMeshIndex);
            for (int sourceIndex = 0; sourceIndex < sourceGraph.Count; sourceIndex++)
            {
                RenderPrefab sourcePrefab = sourceGraph[sourceIndex];
                string cloneName = SurfaceVariants.BuildAssetName(
                    sourcePrefab.name,
                    $"_AUVP_{ownerId}_L{sourceIndex}_{timestamp}",
                    kNameLimit);
                RenderPrefab duplicate = prefabSystem.DuplicatePrefab(sourcePrefab, cloneName) as RenderPrefab;
                if (duplicate == null)
                {
                    throw new InvalidOperationException(
                        $"AnimUV+ failed to duplicate building render prefab '{sourcePrefab.name}'.");
                }

                transaction.RecordDuplicate(duplicate);
                transaction.DiscardComponent<AnimUVSurfaceOwnership>(duplicate);
                duplicates.Add(sourcePrefab, duplicate);
            }

            foreach (KeyValuePair<RenderPrefab, RenderPrefab> duplicatePair in duplicates)
            {
                RenderPrefab sourcePrefab = duplicatePair.Key;
                RenderPrefab duplicatePrefab = duplicatePair.Value;
                if (!sourcePrefab.TryGet<LodProperties>(out LodProperties sourceLods) ||
                    sourceLods?.m_LodMeshes == null ||
                    !duplicatePrefab.TryGet<LodProperties>(out LodProperties cloneLods) ||
                    cloneLods == null)
                {
                    continue;
                }

                cloneLods.m_LodMeshes = sourceLods.m_LodMeshes
                    .Select(lod => lod != null && duplicates.TryGetValue(lod, out RenderPrefab copy) ? copy : lod)
                    .ToArray();
            }

            RenderPrefab ownedRoot = duplicates[previousRoot];
            parentPrefab.m_Meshes[objectMeshIndex].m_Mesh = ownedRoot;
            target.renderPrefab = ownedRoot;
            target.source += " (AnimUV+ owned duplicate)";
            prefabSystem.UpdatePrefab(parentPrefab, selectedEntity);
        }

        internal static bool TryReuse(
            MaterialTarget target, List<RenderPrefab> graph)
        {
            if (target.parentPrefab.m_Meshes == null ||
                target.objectMeshIndex < 0 ||
                target.objectMeshIndex >= target.parentPrefab.m_Meshes.Length ||
                target.parentPrefab.m_Meshes[target.objectMeshIndex]?.m_Mesh != target.renderPrefab)
            {
                return false;
            }

            string name = target.renderPrefab.name ?? string.Empty;
            string identityToken = $"_AUVP_{GetOwnerId(target.parentPrefab, target.objectMeshIndex)}_";
            string legacyToken = $"_AnimUVPlus_{target.parentPrefab.name}_Mesh{target.objectMeshIndex}_";
            bool hasOwnerTag =
                name.IndexOf(identityToken, StringComparison.Ordinal) >= 0 ||
                name.IndexOf(legacyToken, StringComparison.Ordinal) >= 0;
            if (!hasOwnerTag || !HasOnlyAnimUVSurfaces(graph))
            {
                return false;
            }

            target.source += " (existing AnimUV+ owned duplicate)";
            return true;
        }

        private static bool HasOnlyAnimUVSurfaces(List<RenderPrefab> graph)
        {
            ShaderLoader.TryGetOpaqueTemplate(out Material opaqueMaterial);
            ShaderLoader.TryGetTransparentTemplate(out Material transparentMaterial);
            int opaqueHash = opaqueMaterial == null
                ? -1
                : AssetDatabase.global.resources.materialLibrary.GetMaterialHash(opaqueMaterial);
            int transparentHash = transparentMaterial == null
                ? -1
                : AssetDatabase.global.resources.materialLibrary.GetMaterialHash(transparentMaterial);
            if (opaqueHash < 0 && transparentHash < 0)
            {
                return false;
            }

            for (int prefabIndex = 0; prefabIndex < graph.Count; prefabIndex++)
            {
                RenderPrefab prefab = graph[prefabIndex];
                if (prefab.materialCount == 0)
                {
                    return false;
                }

                for (int materialSlot = 0; materialSlot < prefab.materialCount; materialSlot++)
                {
                    if (!VTSurfaces.IsTwoStackVT(prefab.GetSurfaceAsset(materialSlot), out int hash) ||
                        (hash != opaqueHash && hash != transparentHash))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static string GetOwnerId(ObjectGeometryPrefab parentPrefab, int objectMeshIndex)
        {
            string parentIdentity =
                parentPrefab.asset?.id.guid.ToString() ?? parentPrefab.name ?? "building";
            return $"{SurfaceVariants.StableHash32(parentIdentity):x8}_M{objectMeshIndex}";
        }
    }
}
