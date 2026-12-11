using System.Collections.Generic;
using Game.Rendering.Debug;
using Game.Prefabs;
using Unity.Entities;
using UnityEngine;

namespace AnimUV_Plus.Systems
{
    internal static class RendererRefresh
    {
        internal static void RestartDebugRenderers(RenderPrefab renderPrefab)
        {
            if (renderPrefab == null) return;
            RenderPrefabRenderer[] renderers = Resources.FindObjectsOfTypeAll<RenderPrefabRenderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                RenderPrefabRenderer renderer = renderers[i];
                if (renderer == null || renderer.m_Prefab != renderPrefab || !renderer.enabled)
                {
                    continue;
                }

                renderer.enabled = false;
                renderer.enabled = true;
            }

        }

        internal static void UpdatePrefabs(
            EditorTargetSelection.MaterialTarget target,
            PrefabSystem prefabSystem,
            Entity selected)
        {
            if (target?.renderPrefab == null || prefabSystem == null)
                throw new System.InvalidOperationException("AnimUV cannot queue refresh for an unavailable target or prefab system.");
            List<RenderPrefab> renderPrefabs =
                EditorTargetSelection.GetLodChain(target.renderPrefab);
            for (int renderIndex = renderPrefabs.Count - 1; renderIndex >= 0; renderIndex--)
            {
                prefabSystem.UpdatePrefab(renderPrefabs[renderIndex], selected);
            }

            if (target.parentPrefab != null)
            {
                prefabSystem.UpdatePrefab(target.parentPrefab, selected);
            }

        }
    }
}
