import { useState } from "react";
import type { ComponentType } from "react";
import { getModule } from "cs2/modding";
import styles from "./EditorPanel.module.scss";
import type { AnimationSettings, FieldDefinition } from "./editorSettings";

type NativeInput = ComponentType<{
    value: number;
    min: number;
    className: string;
    onChange: (value: number) => void;
}>;

const IntInput: NativeInput = getModule("game-ui/common/input/text/int-input.tsx", "IntInput");

type NumericFieldProps = {
    settingKey: keyof AnimationSettings;
    label: string;
    value: number;
    onChange: (key: keyof AnimationSettings, value: number) => void;
};

export const NumericField = ({
    settingKey,
    label,
    value,
    onChange,
}: NumericFieldProps) => {
    const [focused, setFocused] = useState(false);
    return (
        <label className={styles.field}>
            <span>{label}</span>
            <span
                className={focused ? `${styles.inputFrame} ${styles.inputFrameFocused}` : styles.inputFrame}
                onFocusCapture={() => setFocused(true)}
                onBlurCapture={() => setFocused(false)}
            >
                <IntInput
                    className={styles.input}
                    min={0}
                    value={value}
                    onChange={(next) => onChange(settingKey, next)}
                />
                <span aria-hidden="true" className={styles.inputBorder} />
            </span>
        </label>
    );
};

type NumericFieldsProps = {
    fields: FieldDefinition[];
    settings: AnimationSettings;
    onChange: (key: keyof AnimationSettings, value: number) => void;
};

export const NumericFields = ({ fields, settings, onChange }: NumericFieldsProps) => (
    <>
        {fields.map((field) => (
            <NumericField
                key={field.key}
                settingKey={field.key}
                label={field.label}
                value={settings[field.key]}
                onChange={onChange}
            />
        ))}
    </>
);
