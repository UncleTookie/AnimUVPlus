using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Colossal.IO.AssetDatabase;
using Colossal.IO.AssetDatabase.VirtualTexturing;
using Colossal.Rendering;
using Game.Prefabs;
using Game.Rendering;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;
using static AnimUV_Plus.Systems.EditorTargetSelection;
using static AnimUV_Plus.Systems.RenderState;

namespace AnimUV_Plus.Systems
{
    internal sealed class Publication
    {
        private readonly PrefabSystem m_Prefabs;
        private readonly BatchManagerSystem m_Batches;
        private readonly TextureStreamingSystem m_TextureStreaming;
        private readonly EntityManager EntityManager;
        private readonly Action<string> m_Report;
        private bool m_WaitingForRefresh;
        private readonly Dictionary<RenderPrefab, BatchRequest> m_Pending =
            new Dictionary<RenderPrefab, BatchRequest>();
        private long m_NextId;
        private long m_LatestId;
        private static readonly FieldInfo s_PropertiesChanged =
            typeof(BatchManagerSystem).GetField("m_PropertiesChanged", BindingFlags.Instance | BindingFlags.NonPublic);

        internal Publication(PrefabSystem prefabs,
            BatchManagerSystem batches, TextureStreamingSystem textures, EntityManager entities,
            Action<string> report)
        {
            m_Prefabs = prefabs;
            m_Batches = batches;
            m_TextureStreaming = textures;
            EntityManager = entities;
            m_Report = report;
            RegisterBatchProperties();
        }

        internal void BeginApply() { m_LatestId = 0; }
        internal void Clear() { m_Pending.Clear(); m_LatestId = 0; }

        internal void Publish(MaterialTarget target, Material template,
            List<AnimationSettings> settings, bool transparent, Entity selected, bool settingsOnly, bool loadMissingMaterials)
        {
            List<RenderPrefab> graph = GetLodChain(target.renderPrefab);
            DropOverlaps(graph);
            bool loadedMaterials = false;
            for (int i = 0; i < graph.Count; i++)
            {
                RenderPrefab prefab = graph[i];
                if (loadMissingMaterials)
                {
                    for (int slot = 0; slot < prefab.materialCount; slot++)
                    {
                        SurfaceAsset surface = prefab.GetSurfaceAsset(slot);
                        if (GetCachedMaterial(surface) != null) continue;
                        prefab.ObtainMaterials(useVT: true);
                        loadedMaterials = true;
                        break;
                    }
                }

                RefreshMaterials(prefab, template, settings[i], transparent);
            }

            if (!settingsOnly)
            {
                if (m_TextureStreaming == null)
                {
                    throw new InvalidOperationException("The texture streaming system is unavailable.");
                }

                m_TextureStreaming.MarkVTAssetsDirty();
                m_TextureStreaming.RefreshVT(AssetDatabase.user);
                RendererRefresh.RestartDebugRenderers(target.renderPrefab);
                // Rebuilding can load materials that were absent during the first pass.
                for (int i = 0; i < graph.Count; i++)
                    RefreshMaterials(graph[i], template, settings[i], transparent);
            }

            if (!settingsOnly || loadedMaterials)
                RendererRefresh.UpdatePrefabs(target, m_Prefabs, selected);

            var request = new BatchRequest(++m_NextId, target.id, target.renderPrefab,
                graph, settings, UnityEngine.Time.realtimeSinceStartup + 30f);
            m_Pending.Add(target.renderPrefab, request);
            m_LatestId = request.operationId;
        }

        internal void Update()
        {
            if (m_WaitingForRefresh && m_Batches != null &&
                s_PropertiesChanged != null &&
                !(bool)s_PropertiesChanged.GetValue(m_Batches))
            {
                m_WaitingForRefresh = false;
            }

            PublishPending();

        }

        private void DropOverlaps(List<RenderPrefab> graph)
        {
            if (m_Pending.Count == 0) return;
            var changedPrefabs = new HashSet<RenderPrefab>(graph);
            var changedSurfaces = new HashSet<SurfaceAsset>();
            foreach (RenderPrefab prefab in changedPrefabs)
                for (int slot = 0; slot < prefab.materialCount; slot++) changedSurfaces.Add(prefab.GetSurfaceAsset(slot));
            foreach (var previous in new List<BatchRequest>(m_Pending.Values))
            {
                if (!previous.graph.Keys.Any(changedPrefabs.Contains) && !previous.settings.Keys.Any(changedSurfaces.Contains)) continue;
                m_Pending.Remove(previous.root);
            }
        }

        private void PublishPending()
        {
            if (m_Pending.Count == 0) return;

            foreach (var request in new List<BatchRequest>(m_Pending.Values))
            {
                try
                {
                    if (request.HasGraphChanged())
                        throw new InvalidOperationException("The target graph changed before deferred publication.");
                    if (UnityEngine.Time.realtimeSinceStartup >= request.deadline)
                        throw new TimeoutException("Timed out waiting for all target batches. Reapply the target to retry.");
                    if (!TryPublishDefaults(request))
                    {
                        continue;
                    }

                    m_Pending.Remove(request.root);
                    if (request.operationId == m_LatestId)
                        m_Report(AnimUVEditorSystem.StatusApplied);
                }
                catch (Exception exception)
                {
                    m_Pending.Remove(request.root);
                    AnimUVPlusMod.log.Error($"AnimUV+ publication {request.operationId} failed for target '{request.targetId}'; saved state retained: {exception}");
                    if (request.operationId == m_LatestId)
                        m_Report(AnimUVEditorSystem.StatusFailed);
                }
            }
        }

        private bool TryPublishDefaults(BatchRequest request)
        {
            if (m_Batches == null || m_Prefabs == null || m_WaitingForRefresh)
            {
                return false;
            }

            ManagedBatches<OptionalProperties> managed = m_Batches.GetManagedBatches();
            if (managed == null)
            {
                return false;
            }

            NativeBatchGroups<CullingData, GroupData, BatchData, InstanceData> native =
                m_Batches.GetNativeBatchGroups(readOnly: false, out JobHandle dependencies);
            dependencies.Complete();

            var covered = new Dictionary<SurfaceAsset, HashSet<int>>();
            var visitedGroups = new HashSet<int>();
            bool allReady = true;
            foreach (RenderPrefab prefab in request.graph.Keys)
            {
                if (!m_Prefabs.TryGetEntity(prefab, out Entity entity) || entity == Entity.Null ||
                    !EntityManager.Exists(entity) || !EntityManager.HasBuffer<BatchGroup>(entity))
                {
                    allReady = false;
                    continue;
                }

                DynamicBuffer<BatchGroup> groups = EntityManager.GetBuffer<BatchGroup>(entity, isReadOnly: true);
                for (int group = 0; group < groups.Length; group++)
                {
                    int index = groups[group].m_GroupIndex;
                    if (index < 0 || index >= native.GetGroupCount() || !native.IsValidGroup(index))
                    {
                        allReady = false;
                        continue;
                    }

                    if (visitedGroups.Add(index))
                    {
                        
                        allReady &= PublishGroupDefaults(request, managed, native, index, covered);
                    }
                }
            }

            return allReady && request.requiredSlots.All(required =>
                covered.TryGetValue(required.Key, out var slots) && required.Value.IsSubsetOf(slots));
        }

        private bool PublishGroupDefaults(
            BatchRequest request,
            ManagedBatches<OptionalProperties> managed,
            NativeBatchGroups<CullingData, GroupData, BatchData, InstanceData> native,
            int groupIndex,
            Dictionary<SurfaceAsset, HashSet<int>> covered)
        {
            bool allReady = true;
            NativeBatchAccessor<BatchData> accessor = native.GetBatchAccessor(groupIndex);
            for (int batchIndex = 0; batchIndex < accessor.Length; batchIndex++)
            {
                int managedIndex = native.GetManagedBatchIndex(groupIndex, batchIndex);
                if (managedIndex < 0)
                {
                    allReady = false;
                    continue;
                }

                CustomBatch batch = managed.GetBatch(managedIndex) as CustomBatch;
                if (batch == null || batch.sourceSurface == null ||
                    !request.settings.TryGetValue(batch.sourceSurface, out var settings))
                {
                    continue;
                }

                WriteDefaults(batch, settings, managed, native, groupIndex, batchIndex);
                if (!covered.TryGetValue(batch.sourceSurface, out var slots))
                {
                    slots = new HashSet<int>();
                    covered.Add(batch.sourceSurface, slots);
                }
                slots.Add(batch.sourceSubMeshIndex);
            }

            return allReady;
        }

        private void WriteDefaults(
            CustomBatch batch, AnimationSettings settings,
            ManagedBatches<OptionalProperties> managed,
            NativeBatchGroups<CullingData, GroupData, BatchData, InstanceData> native,
            int groupIndex, int batchIndex)
        {
            if (batch.material == null || batch.material.shader == null)
                throw new InvalidOperationException("A target batch material is unavailable.");
            Material template = batch.sourceSurface.GetTemplateMaterial();
            if (template == null || batch.material.shader != template.shader)
                throw new InvalidOperationException("A target managed-batch shader does not match its saved template.");
            NativeBatchPropertyAccessor actualProperties = native.GetBatchPropertyAccessor(groupIndex, batchIndex);
            var names = new HashSet<int>();
            uint propertySize = 0;
            for (int property = 0; property < actualProperties.PropertyCount; property++)
                names.Add(actualProperties.GetMetaData(property, ref propertySize).NameID);
            foreach (var (name, _) in AnimationSettings.BatchProperties)
            {
                if (!names.Contains(Shader.PropertyToID(name)))
                {
                    throw new InvalidOperationException($"The target batch layout is missing '{name}'.");
                }
            }

            BatchFlags flags = batch.sourceFlags;
            if (!m_Batches.IsMotionVectorsEnabled()) flags &= ~BatchFlags.MotionVectors;
            if (!m_Batches.IsLodFadeEnabled()) flags &= ~BatchFlags.LodFade;
            NativeBatchProperties properties = managed.GetBatchProperties(batch.material.shader, new OptionalProperties(flags, batch.sourceType));
            try
            {
                batch.sourceSurface.LoadProperties(useVT: true);
                var floats = new Dictionary<string, float>(batch.sourceSurface.floats);
                foreach (var (name, getValue) in AnimationSettings.BatchProperties)
                {
                    floats[name] = getValue(settings);
                }
                managed.SetDefaults(template, floats, batch.sourceSurface.ints, batch.sourceSurface.vectors,
                    batch.sourceSurface.colors, batch.customProps, properties, native.GetBatchDefaultsAccessor(groupIndex, batchIndex));
            }
            finally
            {
                batch.sourceSurface.UnloadProperties();
            }
        }

        private void RegisterBatchProperties()
        {
            if (s_PropertiesChanged == null ||
                s_PropertiesChanged.FieldType != typeof(bool))
            {
                throw new MissingFieldException(
                    typeof(BatchManagerSystem).FullName,
                    "m_PropertiesChanged");
            }

            ManagedBatches<OptionalProperties> managedBatches =
                m_Batches.GetManagedBatches();
            if (managedBatches == null)
            {
                throw new InvalidOperationException(
                    "AnimUV+ cannot register opaque animation batch properties because " +
                    "BatchManagerSystem managed batches are unavailable.");
            }

            foreach (var (propertyName, _) in AnimationSettings.BatchProperties)
            {
                managedBatches.RegisterMaterialPropertyType(
                    propertyName,
                    typeof(float),
                    false,
                    default(MaterialPropertyDefaultValue),
                    false,
                    false);
            }

            s_PropertiesChanged.SetValue(m_Batches, true);
            m_WaitingForRefresh = true;
        }

        private static void RefreshMaterials(RenderPrefab prefab, Material template, AnimationSettings settings, bool transparent)
        {
            for (int slot = 0; slot < prefab.materialCount; slot++)
            {
                SurfaceAsset surface = prefab.GetSurfaceAsset(slot);
                Material cached = surface == null ? null : GetCachedMaterial(surface);
                if (!ReferenceEquals(cached, null))
                    RefreshMaterial(cached, template, settings, transparent);
            }
        }

        private static void RefreshMaterial(Material material, Material template, AnimationSettings settings, bool transparent)
        {
            if (material == null || template == null || template.shader == null || material.shader != template.shader)
                throw new InvalidOperationException("AnimUV cached preview material does not match the saved template; live publication was not completed.");
            settings.ApplyTo(material);
            if (transparent) ApplyTransparency(material);
            else ApplyAlphaClip(material);
        }

        private sealed class BatchRequest
        {
            internal readonly long operationId;
            internal readonly string targetId;
            internal readonly RenderPrefab root;
            internal readonly float deadline;
            internal readonly Dictionary<RenderPrefab, SurfaceAsset[]> graph = new Dictionary<RenderPrefab, SurfaceAsset[]>();
            internal readonly Dictionary<SurfaceAsset, AnimationSettings> settings =
                new Dictionary<SurfaceAsset, AnimationSettings>();
            internal readonly Dictionary<SurfaceAsset, HashSet<int>> requiredSlots = new Dictionary<SurfaceAsset, HashSet<int>>();

            internal BatchRequest(long operationId, string targetId, RenderPrefab root,
                List<RenderPrefab> prefabs, List<AnimationSettings> lodSettings, float deadline)
            {
                if (root == null || prefabs.Count == 0 || prefabs.Count != lodSettings.Count)
                    throw new InvalidOperationException("AnimUV batch publication requires a complete LOD/settings snapshot.");
                this.operationId = operationId;
                this.targetId = targetId;
                this.root = root;
                this.deadline = deadline;
                for (int i = 0; i < prefabs.Count; i++)
                {
                    RenderPrefab prefab = prefabs[i];
                    if (prefab == null || prefab.materialCount <= 0)
                        throw new InvalidOperationException("AnimUV batch publication contains an unavailable prefab.");
                    var surfaces = new SurfaceAsset[prefab.materialCount];
                    for (int slot = 0; slot < surfaces.Length; slot++)
                    {
                        SurfaceAsset surface = prefab.GetSurfaceAsset(slot);
                        if (surface == null) throw new InvalidOperationException("AnimUV batch publication contains a missing surface.");
                        if (settings.TryGetValue(surface, out var previous) && !previous.Equals(lodSettings[i]))
                            throw new InvalidOperationException("A shared AnimUV surface has conflicting LOD settings.");
                        surfaces[slot] = surface;
                        settings[surface] = lodSettings[i];
                        if (!requiredSlots.TryGetValue(surface, out var slots))
                            requiredSlots.Add(surface, slots = new HashSet<int>());
                        slots.Add(slot);
                    }
                    graph.Add(prefab, surfaces);
                }
            }

            internal bool HasGraphChanged()
            {
                if (root == null) return true;
                List<RenderPrefab> current = EditorTargetSelection.GetLodChain(root);
                if (current.Count != graph.Count) return true;
                foreach (RenderPrefab prefab in current)
                {
                    if (prefab == null || !graph.TryGetValue(prefab, out var surfaces) || prefab.materialCount != surfaces.Length) return true;
                    for (int slot = 0; slot < surfaces.Length; slot++)
                        if (prefab.GetSurfaceAsset(slot) != surfaces[slot]) return true;
                }
                return false;
            }
        }
    }
}
