import styles from "./EditorPanel.module.scss";
import { Dropdown } from "./Dropdown";
import type { TargetMode, MaterialTargetOption } from "./editorSettings";

type TargetSelectionProps = {
    mode?: TargetMode;
    targets: MaterialTargetOption[];
    selectedTarget: MaterialTargetOption | null;
    disabled: boolean;
    onSelect: (targetId: string) => void;
};

const assetTypeDisplay = {
    building: { label: "Building", className: styles.assetTypeNameBuilding },
    prop: { label: "Prop", className: styles.assetTypeNameProp },
    none: { label: "No target", className: "" },
};

export const SelectedAssetType = ({ mode }: { mode?: TargetMode }) => {
    const { label, className } = assetTypeDisplay[mode ?? "none"];

    return (
        <div className={styles.assetTarget}>
            <div className={styles.sectionLabel}>
                <span>Selected Asset Type: </span>
                <span className={`${styles.assetTypeName} ${className}`}>{label}</span>
            </div>
        </div>
    );
};

export const TargetSelection = ({
    mode,
    targets,
    selectedTarget,
    disabled,
    onSelect,
}: TargetSelectionProps) =>
    mode === "building" || targets.length > 1 ? (
        <div className={styles.targetPicker}>
            <div className={styles.groupLabel}>{mode === "building" ? "Building mesh" : "Prop mesh"}</div>
            <Dropdown
                disabled={disabled || !selectedTarget}
                options={selectedTarget ? targets.map((target) => ({ value: target.id, label: target.label })) : [{ value: "", label: "No targets" }]}
                value={selectedTarget?.id ?? ""}
                onChange={onSelect}
            />
        </div>
    ) : null;
