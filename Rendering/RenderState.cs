using System.Collections.Generic;
using System.Reflection;
using Colossal.IO.AssetDatabase;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace AnimUV_Plus.Systems
{
    internal static class RenderState
    {
        private static readonly FieldInfo s_SurfaceMaterialInstance = typeof(SurfaceAsset).GetField("m_Instance", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<string, float> s_AlphaClipFloats = new Dictionary<string, float>
        {
            ["_AlphaCutoffEnable"] = 1f,
            ["_AlphaCutoff"] = 0.5f,
            ["_SurfaceType"] = 0f,
            ["_BlendMode"] = 0f,
            ["_ZWrite"] = 1f
        };

        private static readonly Dictionary<string, float> s_TransparentFloats = new Dictionary<string, float>
        {
            ["_AlphaCutoffEnable"] = 1f,
            ["_AlphaCutoff"] = 0.001f,
            ["_AlphaCutoffShadow"] = 0.5f,
            ["_UseShadowThreshold"] = 1f,
            ["_SurfaceType"] = 1f,
            ["_BlendMode"] = 0f,
            ["_EnableBlendModePreserveSpecularLighting"] = 1f,
            ["_ZWrite"] = 0f,
            ["_TransparentZWrite"] = 0f,
            ["_TransparentSortPriority"] = 0f,
            ["_SrcBlend"] = (float)UnityEngine.Rendering.BlendMode.One,
            ["_DstBlend"] = (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha,
            ["_ZTestTransparent"] = (float)UnityEngine.Rendering.CompareFunction.LessEqual
        };

        internal static void ApplyAlphaClip(Material material)
        {
            if (material == null) throw new System.InvalidOperationException("AnimUV material is unavailable.");
            ApplyFloatPreset(material, s_AlphaClipFloats);
            HDMaterial.ValidateMaterial(material);
            ApplyFloatPreset(material, s_AlphaClipFloats);
            material.EnableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 2475;
        }

        internal static void ApplyAlphaClip(SurfaceAsset surfaceAsset)
        {
            Dictionary<string, float> floats = new Dictionary<string, float>(surfaceAsset.floats);
            ApplyFloatPreset(floats, s_AlphaClipFloats);
            SetFloatIfPresent(floats, "_TransparentSortPriority", 0f);
            surfaceAsset.UpdateFloats(floats);
            HashSet<string> keywords = new HashSet<string>(surfaceAsset.keywords);
            keywords.Add("_ALPHATEST_ON");
            keywords.Remove("_SURFACE_TYPE_TRANSPARENT");
            surfaceAsset.UpdateKeywords(keywords);
        }

        internal static void ApplyTransparency(Material material)
        {
            if (material == null) throw new System.InvalidOperationException("AnimUV material is unavailable.");
            ApplyFloatPreset(material, s_TransparentFloats);
            HDMaterial.ValidateMaterial(material);
            ApplyFloatPreset(material, s_TransparentFloats);
            material.EnableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
        }

        internal static bool IsCachedShaderCompatible(SurfaceAsset surface, Material template)
        {
            if (surface == null) return false;
            Material cached = GetCachedMaterial(surface);
            if (ReferenceEquals(cached, null)) return true;
            return cached != null && cached.shader == template.shader;
        }

        internal static Material GetCachedMaterial(SurfaceAsset surface)
        {
            // keeps VT atlas from accidentally getting cleared.
            if (s_SurfaceMaterialInstance == null || s_SurfaceMaterialInstance.FieldType != typeof(Material))
                throw new System.MissingFieldException(typeof(SurfaceAsset).FullName, "m_Instance");
            return (Material)s_SurfaceMaterialInstance.GetValue(surface);
        }

        internal static void ApplyTransparency(SurfaceAsset surfaceAsset)
        {
            Dictionary<string, float> floats = new Dictionary<string, float>(surfaceAsset.floats);
            ApplyFloatPreset(floats, s_TransparentFloats);
            floats["_EnableBlendModePreserveSpecularLighting"] = 1f;
            floats["_SrcBlend"] = (float)UnityEngine.Rendering.BlendMode.One;
            floats["_DstBlend"] = (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;
            surfaceAsset.UpdateFloats(floats);
            Dictionary<string, int> ints = new Dictionary<string, int>(surfaceAsset.ints);
            ints["_TransparentSortPriority"] = 0;
            surfaceAsset.UpdateInts(ints);
            HashSet<string> keywords = new HashSet<string>(surfaceAsset.keywords);
            keywords.Add("_ALPHATEST_ON");
            keywords.Add("_SURFACE_TYPE_TRANSPARENT");
            surfaceAsset.UpdateKeywords(keywords);
        }

        private static void ApplyFloatPreset(Material material, Dictionary<string, float> preset)
        {
            foreach (KeyValuePair<string, float> entry in preset)
                SetFloatIfPresent(material, entry.Key, entry.Value);
        }

        private static void ApplyFloatPreset(Dictionary<string, float> floats, Dictionary<string, float> preset)
        {
            foreach (KeyValuePair<string, float> entry in preset)
                SetFloatIfPresent(floats, entry.Key, entry.Value);
        }

        internal static void SetFloatIfPresent(Material material, string propertyName, float value)
        {
            if (material.HasProperty(propertyName))
            {
                material.SetFloat(propertyName, value);
            }
        }

        private static void SetFloatIfPresent(Dictionary<string, float> floats, string propertyName, float value)
        {
            if (floats.ContainsKey(propertyName))
            {
                floats[propertyName] = value;
            }
        }
    }
}
