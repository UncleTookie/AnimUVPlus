import singleIcon from "../images/single_anim.svg";
import multiIcon from "../images/multi_anim.svg";
import scrollIcon from "../images/scroll_anim.svg";
import styles from "./EditorPanel.module.scss";
import type { AnimationMode, ShaderMode } from "./editorSettings";

const animationModes: Array<[AnimationMode, string, string]> = [
    ["single", "Single", singleIcon],
    ["multi", "Multi", multiIcon],
    ["scroll", "Scroll", scrollIcon],
];

type AnimationTabsProps = {
    mode: AnimationMode;
    disabled: boolean;
    onChange: (mode: AnimationMode) => void;
};

export const AnimationTabs = ({ mode, disabled, onChange }: AnimationTabsProps) => (
    <div className={styles.animationTabs}>
        {animationModes.map(([value, label, icon]) => (
            <button
                key={value}
                className={`${styles.animationTab} ${mode === value ? styles.animationTabActive : ""}`}
                aria-pressed={mode === value}
                disabled={disabled}
                onClick={() => onChange(value)}
                type="button"
            >
                <img className={styles.animationTabIcon} src={icon} alt="" />
                <span>{label}</span>
            </button>
        ))}
    </div>
);

type ChoiceRowProps<T extends string> = {
    label: string;
    options: ReadonlyArray<readonly [T, string]>;
    value: T;
    disabled: boolean;
    onChange: (value: T) => void;
};

export const ChoiceRow = <T extends string,>({ label, options, value, disabled, onChange }: ChoiceRowProps<T>) => (
    <div className={styles.choiceRow}>
        <div className={styles.groupLabel}>{label}</div>
        <div className={styles.shaderToggle} role="group" aria-label={label}>
            {options.map(([option, text]) => (
                <button
                    key={option}
                    className={`${styles.shaderOption} ${value === option ? styles.shaderOptionActive : ""}`}
                    aria-pressed={value === option}
                    disabled={disabled}
                    onClick={() => onChange(option)}
                    type="button"
                >
                    <span>{text}</span>
                </button>
            ))}
        </div>
    </div>
);

export const ShaderModeToggle = ({ mode, disabled, onChange }: {
    mode: ShaderMode;
    disabled: boolean;
    onChange: (mode: ShaderMode) => void;
}) => (
    <div className={styles.shaderModeGroup}>
        <ChoiceRow
            label="Shader Mode"
            options={[["default", "Default"], ["transparent", "Transparent"]]}
            value={mode}
            disabled={disabled}
            onChange={onChange}
        />
    </div>
);
