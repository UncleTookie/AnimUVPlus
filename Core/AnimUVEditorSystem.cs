using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Colossal.IO.AssetDatabase;
using Colossal.IO.AssetDatabase.VirtualTexturing;
using Colossal.Json;
using Colossal.UI.Binding;
using Game;
using Game.Prefabs;
using Game.Rendering;
using Game.UI;
using Game.UI.Editor;
using Unity.Entities;
using UnityEngine.Scripting;
using static AnimUV_Plus.Systems.EditorTargetSelection;

namespace AnimUV_Plus.Systems
{
    public partial class AnimUVEditorSystem : UISystemBase
    {
        private const string kGroup = "animUVPlus";
        private static readonly FieldInfo s_SelectedEntityField = typeof(InspectorPanelSystem).GetField("m_CurrentSelectedEntity", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo s_ParentObjectField = typeof(InspectorPanelSystem).GetField("m_ParentObject", BindingFlags.Instance | BindingFlags.NonPublic);
        private bool m_InspectorCompatible;
        private const string StatusIncompatible = "AnimUV+ is incompatible with this game version. Apply is disabled.";

        private PrefabSystem m_PrefabSystem;
        private InspectorPanelSystem m_InspectorPanelSystem;
        private ShaderApplication m_Apply;
        private Publication m_Publication;
        private List<MaterialTarget> m_Targets;
        internal const string StatusReady = "Ready";
        internal const string StatusApplied = "Changes successfully applied";
        internal const string StatusFailed = "Failed to apply changes, see error logs.";
        private const double kSuccessSeconds = 3;
        private double m_SuccessUntil;
        private string m_Status = StatusReady;
        public override GameMode gameMode => GameMode.Editor;

        public struct AnimUVMaterialTargetOption : IJsonWritable
        {
            public string id;
            public string mode;
            public string label;
            public string detail;
            public int objectMeshIndex;
            public int materialSlot;
            public int textureWidth;
            public int textureHeight;

            public void Write(IJsonWriter writer)
            {
                writer.TypeBegin(nameof(AnimUVMaterialTargetOption));
                writer.PropertyName("id");
                writer.Write(id);
                writer.PropertyName("mode");
                writer.Write(mode);
                writer.PropertyName("label");
                writer.Write(label);
                writer.PropertyName("detail");
                writer.Write(detail);
                writer.PropertyName("objectMeshIndex");
                writer.Write(objectMeshIndex);
                writer.PropertyName("materialSlot");
                writer.Write(materialSlot);
                writer.PropertyName("textureWidth");
                writer.Write(textureWidth);
                writer.PropertyName("textureHeight");
                writer.Write(textureHeight);
                writer.TypeEnd();
            }
        }

        public struct AnimUVApplyRequest : IJsonReadable
        {
            public string targetId;
            public string shaderMode;
            public AnimationSettings settings;

            public void Read(IJsonReader reader)
            {
                reader.ReadMapBegin();
                reader.ReadProperty("targetId");
                reader.Read(out targetId);
                reader.ReadProperty("shaderMode");
                reader.Read(out shaderMode);
                reader.ReadProperty("settings");
                settings.Read(reader);
                reader.ReadMapEnd();
            }
        }

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            var missing = new List<string>();
            if (s_SelectedEntityField?.FieldType != typeof(Entity))
                missing.Add("InspectorPanelSystem.m_CurrentSelectedEntity");
            if (s_ParentObjectField == null || !s_ParentObjectField.FieldType.IsAssignableFrom(typeof(ObjectGeometryPrefab)))
                missing.Add("InspectorPanelSystem.m_ParentObject");
            m_InspectorCompatible = missing.Count == 0;
            if (!m_InspectorCompatible)
                AnimUVPlusMod.log.Error($"AnimUV+ inspector compatibility check failed on game version {UnityEngine.Application.version}: {string.Join(", ", missing)}.");

            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_InspectorPanelSystem = World.GetOrCreateSystemManaged<InspectorPanelSystem>();
            m_Publication = new Publication(m_PrefabSystem,
                World.GetOrCreateSystemManaged<BatchManagerSystem>(),
                World.GetOrCreateSystemManaged<TextureStreamingSystem>(), EntityManager,
                SetStatus);
            m_Apply = new ShaderApplication(m_PrefabSystem, m_Publication, SetStatus);

            AddUpdateBinding(new GetterValueBinding<string>(kGroup, "selectionLabel", GetSelectionLabel));
            AddUpdateBinding(new GetterValueBinding<bool>(kGroup, "canApplyPreview", CanApply));
            AddUpdateBinding(new GetterValueBinding<bool>(kGroup, "isApplyingPreview", () => m_Apply.IsApplying));
            AddUpdateBinding(new GetterValueBinding<string>(kGroup, "status", () => m_InspectorCompatible ? m_Status : StatusIncompatible));
            AddUpdateBinding(new GetterValueBinding<AnimUVMaterialTargetOption[]>(kGroup, "materialTargets", GetTargetOptions, new ArrayWriter<AnimUVMaterialTargetOption>(new ValueWriter<AnimUVMaterialTargetOption>())));
            AddBinding(new TriggerBinding<AnimationSettings>(kGroup, "applyAnimUVPlusShader", settings => Dispatch(null, null, settings, false), new ValueReader<AnimationSettings>()));
            AddBinding(new TriggerBinding<AnimationSettings>(kGroup, "applyAnimUVPlusTransparentShader", settings => Dispatch(null, null, settings, true), new ValueReader<AnimationSettings>()));
            AddBinding(new TriggerBinding<AnimUVApplyRequest>(kGroup, "applyAnimUVPlusShaderToTarget", request => Dispatch(request.targetId, request.shaderMode, request.settings, false, true), new ValueReader<AnimUVApplyRequest>()));
            AddBinding(new TriggerBinding<AnimUVApplyRequest>(kGroup, "applyAnimUVPlusTransparentShaderToTarget", request => Dispatch(request.targetId, request.shaderMode, request.settings, true, true), new ValueReader<AnimUVApplyRequest>()));
        }

        private void SetStatus(string status)
        {
            m_Status = status;
            if (status == StatusApplied)
                m_SuccessUntil = UnityEngine.Time.realtimeSinceStartupAsDouble + kSuccessSeconds;
        }

        protected override void OnUpdate()
        {
            m_Targets = null;
            if (m_Status == StatusApplied && UnityEngine.Time.realtimeSinceStartupAsDouble >= m_SuccessUntil)
                m_Status = StatusReady;

            base.OnUpdate();
            m_Publication.Update();
        }

        protected override void OnDestroy()
        {
            m_Publication?.Clear();
            m_Apply?.Restore();
            base.OnDestroy();
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            m_Targets = null;
            m_Publication?.Clear();
            m_Apply?.Restore();
            m_Status = StatusReady;
        }

        private void Dispatch(string targetId, string mode, AnimationSettings settings, bool transparent, bool targeted = false)
        {
            if (!m_InspectorCompatible) return;
            try
            {
                m_Targets = null;
                if (targeted && !string.Equals(mode, transparent ? "transparent" : "opaque", StringComparison.Ordinal))
                {
                    AnimUVPlusMod.log.Warn("AnimUV rejected a shader-mode dispatch mismatch.");
                    m_Status = StatusFailed;
                    return;
                }
                MaterialTarget target = targeted
                    ? GetTargets().Find(candidate => string.Equals(candidate.id, targetId, StringComparison.Ordinal))
                    : GetTargets().FirstOrDefault();

                if (target == null)
                {
                    m_Status = StatusFailed;
                    return;
                }

                Entity selected = s_SelectedEntityField?.GetValue(m_InspectorPanelSystem) is Entity entity &&
                    entity != Entity.Null && EntityManager.Exists(entity) ? entity : Entity.Null;
                m_Apply.Apply(target, settings, transparent, selected);
            }
            catch (Exception exception)
            {
                AnimUVPlusMod.log.Error(exception);
                m_Status = StatusFailed;
            }
            finally { m_Targets = null; }
        }

        private bool CanApply()
        {
            return !m_Apply.IsApplying && GetTargets().Count > 0;
        }

        private string GetSelectionLabel()
        {
            List<MaterialTarget> targets = GetTargets();
            if (targets.Count == 0)
            {
                return "No render prefab selected";
            }

            MaterialTarget target = targets[0];
            string parent = target.parentPrefab == null ? string.Empty : $"{target.parentPrefab.name} -> ";
            int meshCount = targets.Count;
            string meshText = meshCount <= 1 ? "1 mesh" : $"{meshCount} meshes";
            return $"{parent}{target.renderPrefab.name} ({target.source}, {meshText})";
        }

        private AnimUVMaterialTargetOption[] GetTargetOptions()
        {
            List<MaterialTarget> targets = GetTargets();
            AnimUVMaterialTargetOption[] options = new AnimUVMaterialTargetOption[targets.Count];

            for (int i = 0; i < targets.Count; i++)
            {
                MaterialTarget target = targets[i];
                bool building = IsBuildingTarget(target.parentPrefab);
                string mode = building ? "building" : "prop";
                string meshLabel = target.objectMeshIndex >= 0 ? $"Mesh {target.objectMeshIndex}" : "Selected mesh";
                string renderName = target.renderPrefab == null ? "<missing render prefab>" : target.renderPrefab.name;
                GetTextureSize(target, out int textureWidth, out int textureHeight);
                options[i] = new AnimUVMaterialTargetOption
                {
                    id = target.id,
                    mode = mode,
                    label = meshLabel,
                    detail = $"{renderName} ({target.renderPrefab.materialCount} material slot{(target.renderPrefab.materialCount == 1 ? string.Empty : "s")} applied together)",
                    objectMeshIndex = target.objectMeshIndex,
                    materialSlot = -1, // A mesh target includes all material slots.
                    textureWidth = textureWidth,
                    textureHeight = textureHeight
                };
            }

            return options;
        }

        private void GetTextureSize(MaterialTarget target, out int textureWidth, out int textureHeight)
        {
            textureWidth = 0;
            textureHeight = 0;

            if (target?.renderPrefab == null || target.renderPrefab.materialCount <= 0)
            {
                return;
            }

            SurfaceAsset sourceSurface = m_Apply.GetSource(target.renderPrefab, 0);

            if (sourceSurface == null)
            {
                return;
            }

            try
            {
                sourceSurface.LoadProperties(useVT: true);
                if ((!sourceSurface.textures.TryGetValue("_BaseColorMap", out TextureAsset textureAsset) &&
                     !sourceSurface.textures.TryGetValue("_MainTex", out textureAsset)) ||
                    textureAsset == null)
                {
                    return;
                }

                textureWidth = textureAsset.width;
                textureHeight = textureAsset.height;
            }
            finally
            {
                sourceSurface.UnloadProperties();
            }
        }

        private List<MaterialTarget> GetTargets()
        {
            if (m_Targets != null) return m_Targets;
            List<MaterialTarget> targets = m_Targets = new List<MaterialTarget>();
            if (!m_InspectorCompatible || m_InspectorPanelSystem == null || !m_InspectorPanelSystem.Enabled)
            {
                return targets;
            }

            switch (m_InspectorPanelSystem.selectedObject)
            {
                case ObjectGeometryPrefab objectGeometryPrefab:
                    AddObjectTargets(targets, objectGeometryPrefab);
                    break;
                case ObjectMeshInfo { m_Mesh: RenderPrefab meshRenderPrefab }:
                {
                    ObjectGeometryPrefab parentPrefab = GetInspectorParent();
                    AddMeshTargets(targets, meshRenderPrefab, parentPrefab, EditorTargetSelection.FindObjectMeshIndex(parentPrefab, meshRenderPrefab), $"{m_InspectorPanelSystem.mode.ToString().ToLowerInvariant()} selected mesh child");
                    break;
                }
                case RenderPrefab renderPrefab:
                {
                    ObjectGeometryPrefab parentPrefab = GetInspectorParent();
                    AddMeshTargets(targets, renderPrefab, parentPrefab, EditorTargetSelection.FindObjectMeshIndex(parentPrefab, renderPrefab), $"{m_InspectorPanelSystem.mode.ToString().ToLowerInvariant()} selected render");
                    break;
                }
            }

            return targets;
        }

        private static void AddObjectTargets(List<MaterialTarget> targets, ObjectGeometryPrefab objectGeometryPrefab)
        {
            ObjectMeshInfo[] meshes = objectGeometryPrefab?.m_Meshes;
            if (meshes == null)
            {
                return;
            }

            for (int i = 0; i < meshes.Length; i++)
            {
                if (meshes[i]?.m_Mesh is RenderPrefab renderPrefab)
                {
                    AddMeshTargets(targets, renderPrefab, objectGeometryPrefab, i, $"object mesh {i}");
                }
            }
        }

        private static void AddMeshTargets(List<MaterialTarget> targets, RenderPrefab renderPrefab, ObjectGeometryPrefab parentPrefab, int objectMeshIndex, string source)
        {
            if (renderPrefab == null)
            {
                return;
            }

            targets.Add(new MaterialTarget
            {
                renderPrefab = renderPrefab,
                parentPrefab = parentPrefab,
                source = source,
                objectMeshIndex = objectMeshIndex
            });
        }

        private ObjectGeometryPrefab GetInspectorParent()
        {
            return s_ParentObjectField?.GetValue(m_InspectorPanelSystem) as ObjectGeometryPrefab;
        }
    }
}
