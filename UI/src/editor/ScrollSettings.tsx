import { useState } from "react";
import styles from "./EditorPanel.module.scss";
import { ChoiceRow } from "./ModeSelectors";
import { NumericField, NumericFields } from "./NumericField";
import { scrollRegionFields } from "./editorSettings";
import type { AnimationSettings } from "./editorSettings";

type ScrollSettingsProps = {
    settings: AnimationSettings;
    regionError: string;
    scrollAxis: "x" | "y";
    scrollDirection: "normal" | "reverse";
    disabled: boolean;
    onSettingChange: (key: keyof AnimationSettings, value: number) => void;
    onScrollChange: (axis: "x" | "y", direction: "normal" | "reverse") => void;
};

export const ScrollSettings = ({
    settings, regionError, scrollAxis, scrollDirection, disabled,
    onSettingChange, onScrollChange,
}: ScrollSettingsProps) => {
    const [isEditingRegion, setIsEditingRegion] = useState(false);

    return (
        <div className={styles.scrollControls}>
            <div className={styles.controlGroup}>
                <ChoiceRow
                    label="Axis"
                    options={[["x", "X"], ["y", "Y"]]}
                    value={scrollAxis}
                    disabled={disabled}
                    onChange={(axis) => onScrollChange(axis, scrollDirection)}
                />
                <ChoiceRow
                    label="Direction"
                    options={[["normal", "Normal"], ["reverse", "Reverse"]]}
                    value={scrollDirection}
                    disabled={disabled}
                    onChange={(direction) => onScrollChange(scrollAxis, direction)}
                />
            </div>
            <div
                className={styles.controlGroup}
                onFocus={() => setIsEditingRegion(true)}
                onBlur={(event) => {
                    if (!event.currentTarget.contains(event.relatedTarget as Node | null)) {
                        setIsEditingRegion(false);
                    }
                }}
            >
                <div className={styles.settingsRows}>
                    <NumericFields fields={scrollRegionFields} settings={settings}
                        onChange={onSettingChange} />
                    <NumericField
                        settingKey="scrollSpeed" label="Cycles/min"
                        value={settings.scrollSpeed}
                        onChange={onSettingChange}
                    />
                </div>
                {!isEditingRegion && regionError && (
                    <div className={styles.regionError} role="alert">{regionError}</div>
                )}
            </div>
        </div>
    );
};
