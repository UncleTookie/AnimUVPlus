using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using Unity.Entities;

namespace AnimUV_Plus.Components
{
    [Serializable]
    public sealed class AnimUVSurfaceOwnership : ComponentBase
    {
        public const int kCurrentVersion = 1;

        [Serializable]
        public sealed class Slot
        {
            public int materialSlot;
            public AssetReference<SurfaceAsset> opaqueSurface;
            public AssetReference<SurfaceAsset> transparentSurface;

            public Slot Clone()
            {
                return new Slot
                {
                    materialSlot = materialSlot,
                    opaqueSurface = CloneReference(opaqueSurface),
                    transparentSurface = CloneReference(transparentSurface)
                };
            }

            private static AssetReference<SurfaceAsset> CloneReference(
                AssetReference<SurfaceAsset> reference)
            {
                return reference == null
                    ? null
                    : new AssetReference<SurfaceAsset>(reference.guid);
            }
        }

        public int version = kCurrentVersion;
        public Slot[] slots = Array.Empty<Slot>();

        public override void GetArchetypeComponents(
            HashSet<ComponentType> components)
        {
        }

        public override void GetPrefabComponents(
            HashSet<ComponentType> components)
        {
        }

        public Slot FindSlot(int materialSlot)
        {
            if (slots == null)
            {
                return null;
            }

            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot != null && slot.materialSlot == materialSlot)
                {
                    return slot;
                }
            }
            return null;
        }

        public Slot GetOrCreateSlot(int materialSlot)
        {
            Slot existing = FindSlot(materialSlot);
            if (existing != null)
            {
                return existing;
            }

            Slot created = new Slot { materialSlot = materialSlot };
            int existingLength = slots?.Length ?? 0;
            Slot[] expanded = new Slot[existingLength + 1];
            if (existingLength > 0)
            {
                Array.Copy(slots, expanded, existingLength);
            }
            expanded[expanded.Length - 1] = created;
            slots = expanded;
            return created;
        }

        public Slot[] CloneSlots()
        {
            if (slots == null)
            {
                return Array.Empty<Slot>();
            }

            Slot[] clone = new Slot[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                clone[i] = slots[i]?.Clone();
            }
            return clone;
        }
    }
}
