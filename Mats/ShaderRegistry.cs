using System;
using System.Collections.Generic;
using System.Linq;
using Colossal.IO.AssetDatabase;
using UnityEngine;

namespace AnimUV_Plus
{
    internal static class ShaderRegistry
    {
        private static readonly string[] s_RequiredProperties =
        {
            "DefaultPVTStack",
            "ExtendedPVTStack",
            "_BaseColorMap",
            "_NormalMap",
            "_MaskMap",
            "_ControlMask",
            "_EmissiveColorMap",
            "DefaultPVTStack_atlasParams0",
            "DefaultPVTStack_atlasParams1",
            "ExtendedPVTStack_atlasParams0",
            "ExtendedPVTStack_atlasParams1"
        };

        internal static bool EnsureRegistered(
            Material material,
            string expectedShaderName,
            string variantLabel)
        {
            bool Reject(string reason)
            {
                AnimUVPlusMod.log.Warn($"AnimUV+ {variantLabel} VT registration failed: {reason}");
                return false;
            }

            if (material == null || material.shader == null)
                return Reject("Missing material or shader.");

            if (!string.Equals(material.shader.name, expectedShaderName, StringComparison.Ordinal))
                return Reject($"Expected '{expectedShaderName}', found '{material.shader.name}'.");

            if (material.shader.keywordSpace.FindKeyword("ENABLE_VT").isValid)
                return Reject("Shader declares the incompatible ENABLE_VT keyword.");

            MaterialStackProperties[] stacks =
            {
                new MaterialStackProperties
                {
                    m_PropertyNames = new[]
                    {
                        "_BaseColorMap",
                        "_NormalMap",
                        "_MaskMap",
                        "_ControlMask"
                    }
                },
                new MaterialStackProperties
                {
                    m_PropertyNames = new[]
                    {
                        "_EmissiveColorMap"
                    }
                }
            };

            foreach (string property in s_RequiredProperties)
            {
                if (!material.HasProperty(property))
                    return Reject($"Missing shader property '{property}'.");
            }

            MaterialLibrary materialLibrary = AssetDatabase.global?.resources?.materialLibrary;
            if (materialLibrary == null)
                return false;

            int existingHash = materialLibrary.GetMaterialHash(material);
            if (existingHash >= 0)
            {
                MaterialLibrary.MaterialDescription existing =
                    materialLibrary.GetMaterialDescription(existingHash);
                bool stacksMatch =
                    HasExpectedStacks(existing?.m_Stacks, stacks);
                bool validExisting =
                    existing?.m_SupportsVT == true &&
                    stacksMatch;
                if (!validExisting)
                    return Reject($"Existing registration {existingHash} is incompatible " +
                        $"(supportsVT={existing?.m_SupportsVT}, stackMappingMatches={stacksMatch}).");

                return true;
            }

            if (materialLibrary.m_Materials == null)
            {
                materialLibrary.m_Materials = new List<MaterialLibrary.MaterialDescription>();
            }

            int hash = MaterialLibrary.CalculateHash(material) & int.MaxValue;
            while (materialLibrary.Contains(hash))
            {
                hash = (hash + 1) & int.MaxValue;
            }

            MaterialLibrary.MaterialDescription description = new MaterialLibrary.MaterialDescription
            {
                m_Hash = hash,
                m_Material = material,
                m_SupportsVT = true,
                m_MipBiasOverride = -1,
                m_Stacks = stacks
            };

            if (!description.IsValid())
                return Reject("CS2 rejected the material description.");

            materialLibrary.m_Materials.Add(description);
            return true;
        }

        private static bool HasExpectedStacks(MaterialStackProperties[] actual, MaterialStackProperties[] expected)
        {
            if (actual == null || actual.Length != expected.Length)
            {
                return false;
            }

            for (int stackIndex = 0; stackIndex < expected.Length; stackIndex++)
            {
                string[] actualNames = actual[stackIndex]?.m_PropertyNames;
                string[] expectedNames = expected[stackIndex].m_PropertyNames;
                if (actualNames == null || !actualNames.SequenceEqual(expectedNames, StringComparer.Ordinal))
                    return false;
            }

            return true;
        }

    }
}
