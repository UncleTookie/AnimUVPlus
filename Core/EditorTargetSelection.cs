using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Game.Prefabs;

namespace AnimUV_Plus.Systems
{
    internal static class EditorTargetSelection
    {
        internal sealed class MaterialTarget
        {
            internal RenderPrefab renderPrefab;
            internal ObjectGeometryPrefab parentPrefab;
            internal string source;
            internal int objectMeshIndex = -1;

            internal string id
            {
                get
                {
                    string mode = IsBuildingTarget(parentPrefab) ? "building" : "prop";
                    string parentName = parentPrefab == null ? "none" : parentPrefab.name;
                    string renderName = renderPrefab == null ? "none" : renderPrefab.name;
                    int parentHash = parentPrefab == null ? 0 : RuntimeHelpers.GetHashCode(parentPrefab);
                    int renderHash = renderPrefab == null ? 0 : RuntimeHelpers.GetHashCode(renderPrefab);
                    return $"{mode}:{parentHash}:{renderHash}:{parentName}:{renderName}:{objectMeshIndex}";
                }
            }
        }

        internal static List<RenderPrefab> GetLodChain(RenderPrefab baseRenderPrefab)
        {
            List<RenderPrefab> renderPrefabs = new List<RenderPrefab>();
            HashSet<RenderPrefab> visited = new HashSet<RenderPrefab>();
            if (baseRenderPrefab == null)
            {
                return renderPrefabs;
            }

            renderPrefabs.Add(baseRenderPrefab);
            visited.Add(baseRenderPrefab);
            for (int renderIndex = 0; renderIndex < renderPrefabs.Count; renderIndex++)
            {
                RenderPrefab renderPrefab = renderPrefabs[renderIndex];
                if (!renderPrefab.TryGet<LodProperties>(out LodProperties lodProperties) || lodProperties?.m_LodMeshes == null)
                {
                    continue;
                }

                foreach (RenderPrefab lodRenderPrefab in lodProperties.m_LodMeshes)
                {
                    if (lodRenderPrefab != null && visited.Add(lodRenderPrefab))
                    {
                        renderPrefabs.Add(lodRenderPrefab);
                    }
                }
            }

            return renderPrefabs;
        }

        internal static int FindObjectMeshIndex(ObjectGeometryPrefab parentPrefab, RenderPrefabBase renderPrefab)
        {
            ObjectMeshInfo[] meshes = parentPrefab?.m_Meshes;
            if (meshes == null || renderPrefab == null)
            {
                return -1;
            }

            for (int i = 0; i < meshes.Length; i++)
            {
                if (meshes[i]?.m_Mesh == renderPrefab)
                {
                    return i;
                }
            }

            return -1;
        }

        internal static bool IsBuildingTarget(ObjectGeometryPrefab parentPrefab) =>
            parentPrefab is BuildingPrefab || parentPrefab is BuildingExtensionPrefab;
    }
}
