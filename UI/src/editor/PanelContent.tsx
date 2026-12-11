import styles from "./EditorPanel.module.scss";
import { NumericFields } from "./NumericField";
import { FrameRanges } from "./FrameRanges";
import { animationGridFields } from "./editorSettings";
import { ShaderModeToggle } from "./ModeSelectors";
import { ScrollSettings } from "./ScrollSettings";
import { TargetSelection } from "./TargetSelection";
import type { EditorSession } from "./useEditorSession";

export const PanelContent = ({ session }: { session: EditorSession }) => {
    return (
        <div className={styles.settingsPanel}>
            <TargetSelection
                mode={session.assetType}
                targets={session.materialTargets}
                selectedTarget={session.selectedTarget}
                disabled={session.isApplying}
                onSelect={session.selectTarget}
            />
            <ShaderModeToggle mode={session.shaderMode} disabled={session.isApplying} onChange={session.selectShaderMode} />
    
            {session.animationMode === "scroll" ? (
                <ScrollSettings
                    settings={session.settings}
                    regionError={session.regionError}
                    scrollAxis={session.scrollAxis}
                    scrollDirection={session.scrollDirection}
                    disabled={session.isApplying}
                    onSettingChange={session.updateSetting}
                    onScrollChange={session.updateScroll}
                />
            ) : (
                <div className={styles.settingsRows}>
                    <NumericFields
                        fields={animationGridFields}
                        settings={session.settings}
                        onChange={session.updateSetting}
                    />
                </div>
            )}
            {session.animationMode === "multi" && (
                <FrameRanges settings={session.settings} disabled={session.isApplying} onChange={session.updateSetting} />
            )}
            {session.rangeError && <div className={styles.regionError} role="alert">{session.rangeError}</div>}
        </div>
    );
};
