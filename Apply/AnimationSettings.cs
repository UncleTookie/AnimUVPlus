using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Colossal.Json;
using Colossal.UI.Binding;
using UnityEngine;

namespace AnimUV_Plus.Systems
{
    public struct AnimationSettings : IJsonReadable
    {
        public float columns;
        public float rows;
        public float frameCount;
        public float frameIndex;
        public float frameStart0;
        public float frameEnd0;
        public float frameStart1;
        public float frameEnd1;
        public float frameStart2;
        public float frameEnd2;
        public float frameStart3;
        public float frameEnd3;
        public float animSpeed;
        public float animMode;
        public float animationType;
        public float scrollSpeed;
        public float scrollDirectionX;
        public float scrollDirectionY;
        public float scrollRegionX;
        public float scrollRegionY;
        public float scrollRegionWidth;
        public float scrollRegionHeight;

        public void Read(IJsonReader reader)
        {
            reader.ReadMapBegin();
            reader.ReadProperty("columns");
            reader.Read(out columns);
            reader.ReadProperty("rows");
            reader.Read(out rows);
            reader.ReadProperty("frameCount");
            reader.Read(out frameCount);
            reader.ReadProperty("frameIndex");
            reader.Read(out frameIndex);
            reader.ReadProperty("frameStart0");
            reader.Read(out frameStart0);
            reader.ReadProperty("frameEnd0");
            reader.Read(out frameEnd0);
            reader.ReadProperty("frameStart1");
            reader.Read(out frameStart1);
            reader.ReadProperty("frameEnd1");
            reader.Read(out frameEnd1);
            reader.ReadProperty("frameStart2");
            reader.Read(out frameStart2);
            reader.ReadProperty("frameEnd2");
            reader.Read(out frameEnd2);
            reader.ReadProperty("frameStart3");
            reader.Read(out frameStart3);
            reader.ReadProperty("frameEnd3");
            reader.Read(out frameEnd3);
            reader.ReadProperty("animSpeed");
            reader.Read(out animSpeed);
            reader.ReadProperty("animMode");
            reader.Read(out animMode);
            reader.ReadProperty("animationType");
            reader.Read(out animationType);
            reader.ReadProperty("scrollSpeed");
            reader.Read(out scrollSpeed);
            reader.ReadProperty("scrollDirectionX");
            reader.Read(out scrollDirectionX);
            reader.ReadProperty("scrollDirectionY");
            reader.Read(out scrollDirectionY);
            reader.ReadProperty("scrollRegionX");
            reader.Read(out scrollRegionX);
            reader.ReadProperty("scrollRegionY");
            reader.Read(out scrollRegionY);
            reader.ReadProperty("scrollRegionWidth");
            reader.Read(out scrollRegionWidth);
            reader.ReadProperty("scrollRegionHeight");
            reader.Read(out scrollRegionHeight);
            reader.ReadMapEnd();
        }
    
        internal static readonly (string name, Func<AnimationSettings, float> getValue)[] BatchProperties =
        {
            ("_AnimColumns", settings => settings.columns),
            ("_AnimRows", settings => settings.rows),
            ("_AnimFrameIndex", settings => settings.frameIndex),
            ("_AnimFrameStart0", settings => settings.frameStart0),
            ("_AnimFrameEnd0", settings => settings.frameEnd0),
            ("_AnimFrameStart1", settings => settings.frameStart1),
            ("_AnimFrameEnd1", settings => settings.frameEnd1),
            ("_AnimFrameStart2", settings => settings.frameStart2),
            ("_AnimFrameEnd2", settings => settings.frameEnd2),
            ("_AnimFrameStart3", settings => settings.frameStart3),
            ("_AnimFrameEnd3", settings => settings.frameEnd3),
            ("_AnimSpeed", settings => settings.animSpeed),
            ("_AnimUVMode", settings => settings.animMode),
            ("_AnimFrameCount", settings => settings.frameCount),
            ("_AnimUVAnimationType", settings => settings.animationType),
            ("_AnimUVScrollSpeed", settings => settings.scrollSpeed),
            ("_AnimUVScrollDirectionX", settings => settings.scrollDirectionX),
            ("_AnimUVScrollDirectionY", settings => settings.scrollDirectionY),
            ("_AnimUVScrollRegionX", settings => settings.scrollRegionX),
            ("_AnimUVScrollRegionY", settings => settings.scrollRegionY),
            ("_AnimUVScrollRegionWidth", settings => settings.scrollRegionWidth),
            ("_AnimUVScrollRegionHeight", settings => settings.scrollRegionHeight),
        };

        internal AnimationSettings Normalize()
        {
            AnimationSettings settings = this;
            settings.columns = NormalizeInteger(settings.columns, 1f);
            settings.rows = NormalizeInteger(settings.rows, 1f);

            double gridCapacity = (double)settings.columns * settings.rows;
            float maxFrames = gridCapacity >= float.MaxValue
                ? float.MaxValue
                : (float)gridCapacity;
            settings.frameCount = Mathf.Clamp(
                NormalizeInteger(settings.frameCount, 1f),
                1f,
                maxFrames);

            float lastFrame = settings.frameCount - 1f;
            settings.frameIndex = NormalizeFrame(settings.frameIndex, lastFrame);
            settings.frameStart0 = NormalizeFrame(settings.frameStart0, lastFrame);
            settings.frameEnd0 = NormalizeFrameEnd(settings.frameEnd0, settings.frameStart0, lastFrame);
            settings.frameStart1 = NormalizeFrame(settings.frameStart1, lastFrame);
            settings.frameEnd1 = NormalizeFrameEnd(settings.frameEnd1, settings.frameStart1, lastFrame);
            settings.frameStart2 = NormalizeFrame(settings.frameStart2, lastFrame);
            settings.frameEnd2 = NormalizeFrameEnd(settings.frameEnd2, settings.frameStart2, lastFrame);
            settings.frameStart3 = NormalizeFrame(settings.frameStart3, lastFrame);
            settings.frameEnd3 = NormalizeFrameEnd(settings.frameEnd3, settings.frameStart3, lastFrame);
            settings.animSpeed = NormalizeNonNegative(settings.animSpeed, 0f);
            settings.animMode = settings.animMode == 1f ? 1f : 0f;
            settings.animationType = Mathf.Clamp(NormalizeInteger(settings.animationType, 0f), 0f, 2f);
            settings.scrollSpeed = NormalizeNonNegative(settings.scrollSpeed, 0f);

            bool verticalScroll = Mathf.Abs(settings.scrollDirectionY) > Mathf.Abs(settings.scrollDirectionX);
            float scrollSign = (verticalScroll ? settings.scrollDirectionY : settings.scrollDirectionX) < 0f ? -1f : 1f;
            settings.scrollDirectionX = verticalScroll ? 0f : scrollSign;
            settings.scrollDirectionY = verticalScroll ? scrollSign : 0f;
            settings.scrollRegionX = NormalizeUnit(settings.scrollRegionX, 0f);
            settings.scrollRegionY = NormalizeUnit(settings.scrollRegionY, 0f);
            settings.scrollRegionWidth = NormalizeExtent(settings.scrollRegionWidth);
            settings.scrollRegionHeight = NormalizeExtent(settings.scrollRegionHeight);
            settings.scrollRegionX = Mathf.Min(settings.scrollRegionX, 1f - settings.scrollRegionWidth);
            settings.scrollRegionY = Mathf.Min(settings.scrollRegionY, 1f - settings.scrollRegionHeight);
            return settings;
        }

        private static float NormalizeInteger(float value, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Max(fallback, Mathf.Floor(value));

        private static float NormalizeFrame(float value, float maximum) =>
            Mathf.Clamp(NormalizeInteger(value, 0f), 0f, maximum);

        private static float NormalizeNonNegative(float value, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Max(0f, value);

        private static float NormalizeFrameEnd(float value, float start, float maximum) =>
            Mathf.Clamp(NormalizeInteger(value, start), start, maximum);

        private static float NormalizeUnit(float value, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);

        private static float NormalizeExtent(float value) =>
            float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? 1f : Mathf.Clamp01(value);

        internal AnimationSettings ForLod(int lodLevel)
        {
            AnimationSettings animationSettings = this;
            if (lodLevel >= 2)
            {
                animationSettings.animSpeed = 0f;
                animationSettings.scrollSpeed = 0f;
            }

            return animationSettings;
        }

        internal void ApplyTo(Material material)
        {
            foreach (var (suffix, value) in GetAliasedValues())
            {
                RenderState.SetFloatIfPresent(material, "_AnimUV" + suffix, value);
                RenderState.SetFloatIfPresent(material, "_Anim" + suffix, value);
            }

            RenderState.SetFloatIfPresent(material, "_AnimMenuPauseOffset", 0f);
        }

        internal void ApplyTo(SurfaceAsset surfaceAsset)
        {
            Dictionary<string, float> floats = new Dictionary<string, float>(surfaceAsset.floats);
            foreach (var (suffix, value) in GetAliasedValues())
            {
                floats["_AnimUV" + suffix] = value;
                floats["_Anim" + suffix] = value;
            }

            floats["_AnimMenuPauseOffset"] = 0f;
            surfaceAsset.UpdateFloats(floats);
        }

        private (string suffix, float value)[] GetAliasedValues() => new[]
        {
            ("Columns", columns),
            ("Rows", rows),
            ("FrameCount", frameCount),
            ("FrameIndex", frameIndex),
            ("FrameStart0", frameStart0),
            ("FrameEnd0", frameEnd0),
            ("FrameStart1", frameStart1),
            ("FrameEnd1", frameEnd1),
            ("FrameStart2", frameStart2),
            ("FrameEnd2", frameEnd2),
            ("FrameStart3", frameStart3),
            ("FrameEnd3", frameEnd3),
            ("Speed", animSpeed),
            ("Mode", animMode),
            ("AnimationType", animationType),
            ("ScrollSpeed", scrollSpeed),
            ("ScrollDirectionX", scrollDirectionX),
            ("ScrollDirectionY", scrollDirectionY),
            ("ScrollRegionX", scrollRegionX),
            ("ScrollRegionY", scrollRegionY),
            ("ScrollRegionWidth", scrollRegionWidth),
            ("ScrollRegionHeight", scrollRegionHeight),
        };
    }
}
