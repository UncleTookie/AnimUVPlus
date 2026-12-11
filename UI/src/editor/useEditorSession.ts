import { useEffect, useRef, useState } from "react";
import { bindValue, trigger, useValue } from "cs2/api";
import { buildApplyRequest, frameRangeError, scrollRegionError, defaultSettings } from "./editorSettings";
import type { AnimationMode, AnimationSettings, MaterialTargetOption, PanelPosition, ShaderMode } from "./editorSettings";

const canApply$ = bindValue<boolean>("animUVPlus", "canApplyPreview", false);
const isApplying$ = bindValue<boolean>("animUVPlus", "isApplyingPreview", false);
const status$ = bindValue<string>("animUVPlus", "status", "Ready");
const materialTargets$ = bindValue<MaterialTargetOption[]>("animUVPlus", "materialTargets", []);

const activeEditorTool$ = bindValue<string | null>("editorTool", "activeTool", null);

// Preserve the user's edits when EditorControls remounts.
let savedDraft: {
    settings: AnimationSettings;
    animationMode: AnimationMode;
    shaderMode: ShaderMode;
    panelPosition: PanelPosition | null;
} = {
    settings: defaultSettings,
    animationMode: "single",
    shaderMode: "default",
    panelPosition: null,
};

export const useEditorSession = () => {
    const activeEditorTool = useValue(activeEditorTool$);
    const [isPanelVisible, setIsPanelVisible] = useState(false);
    const [panelPosition, setPanelPosition] = useState<PanelPosition | null>(savedDraft.panelPosition);
    const [settings, setSettings] = useState<AnimationSettings>(savedDraft.settings);
    const [animationMode, setAnimationMode] = useState<AnimationMode>(savedDraft.animationMode);
    const [shaderMode, setShaderMode] = useState<ShaderMode>(savedDraft.shaderMode);
    const [selectedTargetId, setSelectedTargetId] = useState("");
    const clearingToolRef = useRef(false);
    const canApply = useValue(canApply$);
    const isApplying = useValue(isApplying$);
    const status = useValue(status$);
    const boundTargets = useValue(materialTargets$);

    useEffect(() => {
        savedDraft = { settings, animationMode, shaderMode, panelPosition };
    }, [settings, animationMode, shaderMode, panelPosition]);

    const materialTargets = Array.isArray(boundTargets) ? boundTargets : [];
    const selectedTarget = materialTargets.find((target) => target.id === selectedTargetId) ?? materialTargets[0] ?? null;
    const assetType = selectedTarget?.mode;
    const rangeError = animationMode === "multi" ? frameRangeError(settings) : "";
    const textureWidth = selectedTarget?.textureWidth ?? 0;
    const textureHeight = selectedTarget?.textureHeight ?? 0;
    const regionError = animationMode === "scroll" ? scrollRegionError(settings, textureWidth, textureHeight) : "";
    const scrollAxis: "x" | "y" = Math.abs(settings.scrollDirectionY) > Math.abs(settings.scrollDirectionX) ? "y" : "x";
    const directionSign = scrollAxis === "y"
        ? (settings.scrollDirectionY < 0 ? -1 : 1)
        : (settings.scrollDirectionX < 0 ? -1 : 1);
    const scrollDirection: "normal" | "reverse" = directionSign < 0 ? "reverse" : "normal";
    const nextTargetId = selectedTarget?.id ?? "";
    useEffect(() => {
        if (nextTargetId !== selectedTargetId) {
            setSelectedTargetId(nextTargetId);
        }
    }, [nextTargetId, selectedTargetId]);

    const updateSetting = (key: keyof AnimationSettings, value: number) => {
        setSettings((current) => ({
            ...current,
            [key]: value,
            ...(key === "frameCount" && current.frameStart0 === 0 && current.frameEnd0 === Math.max(0, current.frameCount - 1)
                ? { frameEnd0: Math.max(0, value - 1) }
                : {}),
        }));
    };

    const updateScroll = (
        axis: "x" | "y",
        direction: "normal" | "reverse",
    ) => {
        const sign = direction === "reverse" ? -1 : 1;

        setSettings((current) => ({
            ...current,
            scrollDirectionX: axis === "x" ? sign : 0,
            scrollDirectionY: axis === "y" ? sign : 0,
        }));
    };

    const applySettings = () => {
        if (!canApply || isApplying || !selectedTarget || regionError || rangeError) {
            return;
        }

        const request = buildApplyRequest(
            selectedTarget.id,
            shaderMode,
            settings,
            animationMode,
            textureWidth,
            textureHeight,
        );
        trigger("animUVPlus", request.triggerName, request.payload);
    };

    useEffect(() => {
        if (!activeEditorTool) {
            clearingToolRef.current = false;
            return;
        }

        if (!clearingToolRef.current && isPanelVisible) {
            setIsPanelVisible(false);
        }
    }, [activeEditorTool, isPanelVisible]);

    const setPanelVisible = (visible: boolean) => {
        if (visible) {
            clearingToolRef.current = true;
            trigger("editorTool", "selectTool", null);
        }
        setIsPanelVisible(visible);
    };

    return {
        isPanelVisible, setPanelVisible,
        position: panelPosition, movePanel: setPanelPosition,
        settings, updateSetting,
        animationMode, selectAnimationMode: setAnimationMode,
        shaderMode, selectShaderMode: setShaderMode,
        assetType, materialTargets, selectedTarget, selectTarget: setSelectedTargetId,
        scrollAxis, scrollDirection, updateScroll,
        canApply: canApply && !regionError && !rangeError, isApplying, status, regionError, rangeError, applySettings,
    };
};

export type EditorSession = ReturnType<typeof useEditorSession>;
