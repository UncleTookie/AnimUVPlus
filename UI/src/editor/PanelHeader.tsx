import metadata from "../../mod.json";
import styles from "./EditorPanel.module.scss";

type PanelHeaderProps = {
    onClose: () => void;
    onMouseDown: (event: React.MouseEvent<HTMLDivElement>) => void;
};

export const PanelHeader = ({ onClose, onMouseDown }: PanelHeaderProps) => (
    <div className={styles.header} onMouseDown={onMouseDown}>
        <div className={styles.title}>AnimUV+</div>
        <div className={styles.headerActions}>
            <button
                className={styles.closeButton}
                onClick={onClose}
                onMouseDown={(event) => event.stopPropagation()}
                aria-label="Close AnimUV+"
                title="Close"
                type="button"
            >
                <img className={styles.closeIcon} src="Media/Glyphs/Close.svg" alt="" />
            </button>
        </div>
    </div>
);
