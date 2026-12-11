using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using Unity.Entities;
using static AnimUV_Plus.Systems.EditorTargetSelection;
using AnimUV_Plus.Components;

namespace AnimUV_Plus.Systems
{
    internal sealed class ApplyTransaction
    {
        private sealed class BuildingSnapshot
        {
            internal ObjectGeometryPrefab parentPrefab;
            internal int objectMeshIndex;
            internal RenderPrefab previousMesh;
            internal string previousSource;
            internal readonly List<RenderPrefab> clonedPrefabs = new List<RenderPrefab>();
            internal readonly Dictionary<RenderPrefab, List<ComponentBase>> clonedComponents =
                new Dictionary<RenderPrefab, List<ComponentBase>>();
        }

        private readonly List<(RenderPrefab prefab, int slot, SurfaceAsset previous)> m_SurfaceSlots =
            new List<(RenderPrefab, int, SurfaceAsset)>();
        private readonly Dictionary<RenderPrefab, bool> m_RenderPrefabs = new Dictionary<RenderPrefab, bool>();
        private readonly List<SurfaceAsset> m_CreatedSurfaces = new List<SurfaceAsset>();
        private readonly Dictionary<RenderPrefab, (bool existed, int version, AnimUVSurfaceOwnership.Slot[] slots)> m_SurfaceOwnership =
            new Dictionary<RenderPrefab, (bool, int, AnimUVSurfaceOwnership.Slot[])>();
        private BuildingSnapshot m_BuildingSnapshot;
        private readonly List<Action> m_RestoreData = new List<Action>();
        private readonly HashSet<SurfaceAsset> m_RecordedSurfaces = new HashSet<SurfaceAsset>();
        internal bool Committed { get; private set; }
        private bool HasRestoreActions => m_RestoreData.Count != 0;
        private readonly List<Exception> m_RollbackErrors = new List<Exception>();

        internal void Commit() => Committed = true;

        private void TryRestore(Action restore)
        {
            try { restore(); }
            catch (Exception exception) { m_RollbackErrors.Add(exception); }
        }

        internal void RecordSurfaceData(SurfaceAsset surface, Action<SurfaceAsset> save)
        {
            if (!m_RecordedSurfaces.Add(surface)) return;
            try
            {
                surface.LoadProperties(useVT: false);
                int hash = surface.materialTemplateHash;
                var floats = new Dictionary<string, float>(surface.floats);
                var ints = new Dictionary<string, int>(surface.ints);
                var keywords = new HashSet<string>(surface.keywords);
                m_RestoreData.Add(() =>
                {
                    try
                    {
                        surface.LoadProperties(useVT: false);
                        surface.SetMaterialHash(hash);
                        surface.UpdateFloats(floats);
                        surface.UpdateInts(ints);
                        surface.UpdateKeywords(keywords);
                        save(surface);
                    }
                    finally { surface.UnloadProperties(); }
                });
            }
            finally { surface.UnloadProperties(); }
        }

        internal void RecordEmissiveState(RenderPrefab prefab)
        {
            bool existed = prefab.TryGet(out EmissiveProperties component);
            bool active = existed && component.active;

            var lights = component?.m_SingleLights == null ? null :
                new List<EmissiveProperties.SingleLightMapping>(component.m_SingleLights);
            m_RestoreData.Add(() =>
            {
                if (!existed) { DiscardComponent<EmissiveProperties>(prefab); return; }
                component.active = active;
                component.m_SingleLights = lights;
            });
        }

        internal void RecordPrefabState(RenderPrefab renderPrefab, SurfaceVariants surfaces)
        {
            if (renderPrefab != null && !m_RenderPrefabs.ContainsKey(renderPrefab))
            {
                m_RenderPrefabs.Add(renderPrefab, renderPrefab.manualVTRequired);
            }

            m_RestoreData.Add(surfaces.CaptureOriginals(renderPrefab));
        }

        internal void RecordSurfaceOwnership(RenderPrefab renderPrefab)
        {
            if (renderPrefab == null || m_SurfaceOwnership.ContainsKey(renderPrefab))
            {
                return;
            }

            bool existed = renderPrefab.TryGet(out AnimUVSurfaceOwnership ownership);
            m_SurfaceOwnership.Add(renderPrefab, existed
                ? (true, ownership.version, ownership.CloneSlots())
                : (false, 0, Array.Empty<AnimUVSurfaceOwnership.Slot>()));
        }

        private void RestoreState()
        {
            for (int i = m_RestoreData.Count - 1; i >= 0; i--)
                TryRestore(m_RestoreData[i]);
            for (int i = m_SurfaceSlots.Count - 1; i >= 0; i--)
            {
                TryRestore(() =>
                {
                    var (prefab, slot, previous) = m_SurfaceSlots[i];
                    if (prefab == null ||
                        slot < 0 ||
                        slot >= prefab.materialCount)
                    {
                        throw new InvalidOperationException("Cannot restore an unavailable AnimUV surface slot.");
                    }

                    prefab.SetSurfaceAsset(slot, previous);
                });
            }

            foreach (var entry in m_SurfaceOwnership)
            {
                TryRestore(() =>
                {
                    RenderPrefab prefab = entry.Key;
                    if (prefab == null)
                    {
                        throw new InvalidOperationException("Cannot restore ownership on an unavailable AnimUV prefab.");
                    }

                    var (existed, version, slots) = entry.Value;
                    if (!existed)
                    {
                        DiscardComponent<AnimUVSurfaceOwnership>(prefab);
                        return;
                    }

                    AnimUVSurfaceOwnership component = prefab.AddOrGetComponent<AnimUVSurfaceOwnership>();
                    component.version = version;
                    component.slots = slots;
                });
            }

            foreach (var entry in m_RenderPrefabs)
            {
                TryRestore(() =>
                {
                    if (entry.Key == null)
                    {
                        throw new InvalidOperationException("Cannot restore state on an unavailable AnimUV prefab.");
                    }

                    entry.Key.manualVTRequired = entry.Value;
                });
            }
        }

        internal void RecordCreatedSurface(SurfaceAsset surface) { m_CreatedSurfaces.Add(surface); }

        internal void RecordBuildingOwnership(MaterialTarget target)
        {
            m_BuildingSnapshot = new BuildingSnapshot
            {
                parentPrefab = target.parentPrefab,
                objectMeshIndex = target.objectMeshIndex,
                previousMesh = target.renderPrefab,
                previousSource = target.source
            };
        }

        internal void RecordDuplicate(RenderPrefab prefab)
        {
            m_BuildingSnapshot.clonedPrefabs.Add(prefab);
            m_BuildingSnapshot.clonedComponents.Add(prefab, new List<ComponentBase>(prefab.components));
        }

        internal void DiscardComponent<T>(RenderPrefab prefab) where T : ComponentBase
        {
            if (!prefab.TryGet<T>(out T component)) return;
            prefab.Remove<T>();

            if (m_BuildingSnapshot != null &&
                m_BuildingSnapshot.clonedComponents.TryGetValue(prefab, out var cloned))
                cloned.Remove(component);
            UnityEngine.Object.Destroy(component);
        }

        internal SurfaceAsset ReplaceSurface(RenderPrefab prefab, int slot, Func<SurfaceAsset> getReplacement)
        {
            m_SurfaceSlots.Add((prefab, slot, prefab.GetSurfaceAsset(slot)));
            SurfaceAsset surface = getReplacement();
            prefab.SetSurfaceAsset(slot, surface);
            return surface;
        }

        internal void Rollback(MaterialTarget target, SurfaceVariants surfaces,
            PrefabSystem prefabs, Entity selected)
        {
            if (m_SurfaceSlots.Count == 0 && m_CreatedSurfaces.Count == 0 &&
                m_BuildingSnapshot == null && !HasRestoreActions &&
                m_SurfaceOwnership.Count == 0 && m_RenderPrefabs.Count == 0) return;

            RestoreState();
            ApplyTransaction.BuildingSnapshot snapshot = m_BuildingSnapshot;
            if (snapshot != null)
            {
                TryRestore(() =>
                {
                    if (snapshot.parentPrefab == null || snapshot.parentPrefab.m_Meshes == null ||
                        snapshot.objectMeshIndex < 0 || snapshot.objectMeshIndex >= snapshot.parentPrefab.m_Meshes.Length ||
                        snapshot.parentPrefab.m_Meshes[snapshot.objectMeshIndex] == null)
                        throw new InvalidOperationException("Cannot restore the building parent mesh reference.");
                    snapshot.parentPrefab.m_Meshes[snapshot.objectMeshIndex].m_Mesh = snapshot.previousMesh;
                    if (target != null)
                    {
                        target.renderPrefab = snapshot.previousMesh;
                        target.source = snapshot.previousSource;
                    }
                });
            }

            bool restoreSucceeded = m_RollbackErrors.Count == 0;
            if (restoreSucceeded)
            {
                if (snapshot != null)
                {
                    for (int i = snapshot.clonedPrefabs.Count - 1; i >= 0; i--)
                    {
                        RenderPrefab duplicate = snapshot.clonedPrefabs[i];
                        if (duplicate == null) continue;
                        TryRestore(() =>
                        {
                            if (!prefabs.RemovePrefab(duplicate))
                                throw new InvalidOperationException($"Could not remove duplicated building child '{duplicate.name}'.");
                            surfaces.Forget(duplicate);

                            var components = new HashSet<ComponentBase>(snapshot.clonedComponents[duplicate]);
                            components.UnionWith(duplicate.components);
                            foreach (ComponentBase component in components)
                                if (component != null) UnityEngine.Object.Destroy(component);
                            UnityEngine.Object.Destroy(duplicate);
                        });
                    }
                }
                for (int i = m_CreatedSurfaces.Count - 1; i >= 0; i--)
                {
                    SurfaceAsset surface = m_CreatedSurfaces[i];
                    if (surface == null || surface.database == null) continue;
                    TryRestore(() =>
                    {

                        VTSurfaceAsset companion = surface.vtSurfaceAsset;

                        if (surface.isObjectLoaded)
                        {
                            surface.Unload();
                        }

                        surface.database.DeleteAsset(surface);
                        if (companion?.database != null)
                        {
                            companion.database.DeleteAsset(companion);
                        }
                    });
                }
            }
            if (snapshot?.parentPrefab != null)
                TryRestore(() => prefabs.UpdatePrefab(snapshot.parentPrefab, selected));
            if (target?.renderPrefab != null)
            {
                TryRestore(() => RendererRefresh.RestartDebugRenderers(target.renderPrefab));
                TryRestore(() => RendererRefresh.UpdatePrefabs(target, prefabs, selected));
            }
            foreach (Exception error in m_RollbackErrors)
            {
                AnimUVPlusMod.log.Error(error);
            }
        }
    }
}
