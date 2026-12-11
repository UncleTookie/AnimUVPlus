import { useState } from "react";
import styles from "./EditorPanel.module.scss";
import { effectiveFrameCount, frameRanges } from "./editorSettings";
import { NumericField } from "./NumericField";
import type { AnimationSettings } from "./editorSettings";

type FrameRangesProps = {
    settings: AnimationSettings;
    disabled: boolean;
    onChange: (key: keyof AnimationSettings, value: number) => void;
};

const rangeColors = ["#b68401", "#c19627", "#cca94d", "#d7bb73"];

export const FrameRanges = ({ settings, disabled, onChange }: FrameRangesProps) => {
    const [selectedRange, setSelectedRange] = useState(0);
    const [startKey, endKey] = frameRanges[selectedRange];
    const showScale = settings.columns > 0 && settings.rows > 0 && settings.frameCount > 0;
    const frameCount = effectiveFrameCount(settings);

    const ranges = frameRanges.map(([firstKey, lastKey]) => {
        const start = Math.min(Math.max(0, settings[firstKey]), frameCount - 1);
        const end = Math.min(Math.max(start, settings[lastKey]), frameCount - 1) + 1;
        return { start, end };
    });
    const boundaries = [...new Set([0, frameCount, ...ranges.flatMap(({ start, end }) => [start, end])])]
        .sort((a, b) => a - b);

    return (
        <div className={styles.frameRanges} role="group" aria-label="Frame ranges">
            <div className={styles.frameRangeControls}>
                <div className={`${styles.field} ${styles.frameRangeChoice}`}>
                    <span>Select Animation Range</span>
                    <div className={`${styles.shaderToggle} ${styles.frameRangeSelectors}`} role="group" aria-label="Select Animation Range">
                        {frameRanges.map(([key], index) => (
                            <button
                                key={key}
                                className={`${styles.shaderOption} ${styles.frameRangeSelector} ${selectedRange === index ? styles.shaderOptionActive : ""}`}
                                style={{ color: rangeColors[index] }}
                                type="button"
                                aria-label={`Animation ${index + 1}`}
                                aria-pressed={selectedRange === index}
                                disabled={disabled}
                                onClick={() => setSelectedRange(index)}
                            >
                                {index + 1}
                            </button>
                        ))}
                    </div>
                </div>
                <div className={styles.frameRangeInputs} role="group" aria-label={`Animation ${selectedRange + 1} frame values`}>
                    <NumericField key={startKey} settingKey={startKey} label="Start" value={settings[startKey]} onChange={onChange} />
                    <NumericField key={endKey} settingKey={endKey} label="End" value={settings[endKey]} onChange={onChange} />
                </div>
            </div>
            {showScale && (
                <div className={styles.frameOverview}>
                    <span>0</span>
                    <div className={styles.frameBar} aria-hidden="true">
                        {boundaries.slice(0, -1).map((start, index) => {
                            const end = boundaries[index + 1];
                            const covers = (range: { start: number; end: number }) =>
                                range.start <= start && range.end >= end;
                            const owner = covers(ranges[selectedRange])
                                ? selectedRange
                                : ranges.findIndex(covers);

                            return (
                                <span
                                    key={start}
                                    style={{ flexGrow: end - start, backgroundColor: rangeColors[owner] }}
                                />
                            );
                        })}
                    </div>
                    <span>{frameCount - 1}</span>
                </div>
            )}
        </div>
    );
};
