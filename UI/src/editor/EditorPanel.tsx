import styles from "./EditorPanel.module.scss";
import { AnimationTabs } from "./ModeSelectors";
import { SelectedAssetType } from "./TargetSelection";
import { useDraggablePanel } from "./useDraggablePanel";
import { PanelHeader } from "./PanelHeader";
import { PanelContent } from "./PanelContent";
import type { EditorSession } from "./useEditorSession";

export const EditorPanel = ({ session }: { session: EditorSession }) => {
    const {
        position, movePanel, setPanelVisible,
        animationMode, selectAnimationMode, assetType, selectedTarget,
        canApply, isApplying, status, applySettings,
    } = session;
    const { panelRef, startDrag } = useDraggablePanel(movePanel, animationMode);

    return (
        <div
            ref={panelRef}
            className={`${styles.panel} ${position ? styles.dragReady : ""}`}
            style={position ? { left: `${position.x}px`, top: `${position.y}px` } : undefined}
        >
            <PanelHeader onClose={() => setPanelVisible(false)} onMouseDown={startDrag} />
            <div className={styles.form}>
                <SelectedAssetType mode={assetType} />

                <AnimationTabs mode={animationMode} disabled={isApplying} onChange={selectAnimationMode} />

                <PanelContent session={session} />

                <button type="button" className={styles.button} disabled={!canApply || !selectedTarget || isApplying} onClick={applySettings}>
                    {isApplying ? "Applying..." : "Apply Shader Properties"}
                </button>
                <div className={styles.status}>{status}</div>
            </div>
        </div>
    );
};
