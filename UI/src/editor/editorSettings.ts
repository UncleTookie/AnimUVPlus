export type AnimationSettings = {
    columns: number;
    rows: number;
    frameCount: number;
    frameIndex: number;
    frameStart0: number;
    frameEnd0: number;
    frameStart1: number;
    frameEnd1: number;
    frameStart2: number;
    frameEnd2: number;
    frameStart3: number;
    frameEnd3: number;
    animSpeed: number;
    scrollSpeed: number;
    scrollDirectionX: number;
    scrollDirectionY: number;
    scrollRegionX: number;
    scrollRegionY: number;
    scrollRegionWidth: number;
    scrollRegionHeight: number;
};

export type ApplySettings = AnimationSettings & {
    animMode: number;
    animationType: number;
};

export type PanelPosition = { x: number; y: number };

export type TargetMode = "prop" | "building";
export type AnimationMode = "single" | "multi" | "scroll";
export type ShaderMode = "default" | "transparent";

export type MaterialTargetOption = {
    id: string;
    mode: TargetMode;
    label: string;
    detail: string;
    objectMeshIndex: number;
    materialSlot: number;
    textureWidth: number;
    textureHeight: number;
};

export type FieldDefinition = { key: keyof AnimationSettings; label: string };

export const defaultSettings: AnimationSettings = {
    columns: 0,
    rows: 0,
    frameCount: 0,
    frameIndex: 0,
    frameStart0: 0,
    frameEnd0: 0,
    frameStart1: 0,
    frameEnd1: 0,
    frameStart2: 0,
    frameEnd2: 0,
    frameStart3: 0,
    frameEnd3: 0,
    animSpeed: 0,
    scrollSpeed: 0,
    scrollDirectionX: 1,
    scrollDirectionY: 0,
    scrollRegionX: 0,
    scrollRegionY: 0,
    scrollRegionWidth: 0,
    scrollRegionHeight: 0,
};

export const animationGridFields: FieldDefinition[] = [
    { key: "columns", label: "Columns" },
    { key: "rows", label: "Rows" },
    { key: "frameCount", label: "Total frames" },
    { key: "animSpeed", label: "Cycles/min" },
];

export const frameRanges = [
    ["frameStart0", "frameEnd0"],
    ["frameStart1", "frameEnd1"],
    ["frameStart2", "frameEnd2"],
    ["frameStart3", "frameEnd3"],
] as const;

export const effectiveFrameCount = (s: AnimationSettings) =>
    Math.max(1, Math.min(s.frameCount, Math.max(1, s.columns) * Math.max(1, s.rows)));

export const frameRangeError = (s: AnimationSettings) => {
    const last = effectiveFrameCount(s) - 1;
    const invalid = frameRanges.findIndex(([start, end]) =>
        !(Number.isInteger(s[start]) && Number.isInteger(s[end]) &&
          0 <= s[start] && s[start] <= s[end] && s[end] <= last));
    return invalid < 0 ? "" : `Range ${invalid + 1}: enter frames from 0 to ${last}, with Start at or before End.`;
};

export const scrollRegionFields: FieldDefinition[] = [
    { key: "scrollRegionWidth", label: "Width" },
    { key: "scrollRegionHeight", label: "Height" },
];

const usesFullTexture = (s: AnimationSettings) =>
    s.scrollRegionWidth === 0 && s.scrollRegionHeight === 0;

export const scrollRegionError = (s: AnimationSettings, width: number, height: number) => {
    if (usesFullTexture(s)) return "";
    if (width <= 0 || height <= 0) return "Texture dimensions are unavailable. Set Width and Height to 0 to use the full texture.";
    if (s.scrollRegionWidth <= 0 || s.scrollRegionHeight <= 0 || s.scrollRegionX < 0 || s.scrollRegionY < 0 ||
        s.scrollRegionX + s.scrollRegionWidth > width || s.scrollRegionY + s.scrollRegionHeight > height)
        return "Enter a positive region inside the texture, or set Width and Height to 0 for the full texture.";
    return "";
};

const normalizeScrollRegion = (settings: AnimationSettings, textureWidth: number, textureHeight: number) => {
    if (usesFullTexture(settings))
        return { scrollRegionX: 0, scrollRegionY: 0, scrollRegionWidth: 1, scrollRegionHeight: 1 };
    const error = scrollRegionError(settings, textureWidth, textureHeight);
    if (error) throw new RangeError(error);
    const { scrollRegionX: pixelX, scrollRegionY: pixelY, scrollRegionWidth: pixelWidth, scrollRegionHeight: pixelHeight } = settings;
    return {
        scrollRegionX: pixelX / textureWidth,
        scrollRegionY: 1 - ((pixelY + pixelHeight) / textureHeight),
        scrollRegionWidth: pixelWidth / textureWidth,
        scrollRegionHeight: pixelHeight / textureHeight,
    };
};

const animationType = { single: 0, multi: 1, scroll: 2 } as const;
const frameMode = { single: 0, multi: 1 } as const;

const getSettingsForApply = (
    settings: AnimationSettings,
    animationMode: AnimationMode,
    textureWidth: number,
    textureHeight: number,
): ApplySettings => {
    if (animationMode === "multi") {
        return { ...settings, animMode: frameMode.multi, animationType: animationType.multi };
    }

    if (animationMode === "scroll") {
        return {
            ...settings,
            animMode: frameMode.single,
            animationType: animationType.scroll,
            ...normalizeScrollRegion(settings, textureWidth, textureHeight),
        };
    }

    return {
        ...settings,
        animMode: frameMode.single,
        animationType: animationType.single,
        frameStart0: 0,
        frameEnd0: Math.max(0, settings.frameCount - 1),
        frameStart1: 0,
        frameEnd1: 0,
        frameStart2: 0,
        frameEnd2: 0,
        frameStart3: 0,
        frameEnd3: 0,
    };
};

export const buildApplyRequest = (
    targetId: string,
    shaderMode: ShaderMode,
    settings: AnimationSettings,
    animationMode: AnimationMode,
    textureWidth: number,
    textureHeight: number,
) => {
    const settingsForApply = getSettingsForApply(
        settings,
        animationMode,
        textureWidth,
        textureHeight,
    );

    return {
        triggerName: shaderMode === "transparent"
            ? "applyAnimUVPlusTransparentShaderToTarget"
            : "applyAnimUVPlusShaderToTarget",
        payload: {
            targetId,
            shaderMode: shaderMode === "transparent" ? "transparent" : "opaque",
            settings: settingsForApply,
        },
    };
};
