import { useEffect, useRef, useState } from "react";
import type { ComponentType, RefAttributes } from "react";
import { getModule } from "cs2/modding";
import { createPortal } from "react-dom";
import { Tooltip } from "cs2/ui";
import styles from "./EditorPanel.module.scss";
import toolbarIcon from "../images/animuv_plus_toolbaricon.svg";

const toolbarStyles = getModule("game-ui/editor/components/toolbar/toolbar.module.scss", "classes");
const toolTheme = getModule("game-ui/editor/themes/editor-tool-button.module.scss", "classes");
const toolbarTheme = { ...toolTheme, icon: [toolTheme.icon, styles.toolbarIcon].join(" ") };
const IconButton: ComponentType<React.ButtonHTMLAttributes<HTMLButtonElement> & RefAttributes<HTMLButtonElement> & {
    src: string;
    selected: boolean;
    theme: typeof toolbarTheme;
    onSelect: () => void;
}> = getModule("game-ui/common/input/button/icon-button.tsx", "IconButton");

type EditorToolbarProps = {
    selected: boolean;
    onSelect: () => void;
};

export const EditorToolbar = ({ selected, onSelect }: EditorToolbarProps) => {
    const [toolbar, setToolbar] = useState<Element | null>(null);
    const buttonRef = useRef<HTMLButtonElement>(null);

    useEffect(() => {
        let current: Element | null = null;
        const findToolbar = () => {
            if (current && document.body.contains(current)) return;
            current = document.getElementsByClassName(toolbarStyles.editorToolbar)[0] ?? null;
            setToolbar(current);
        };

        findToolbar();
        const observer = new MutationObserver(findToolbar);
        observer.observe(document.body, { childList: true, subtree: true });
        return () => observer.disconnect();
    }, []);

    return toolbar ? createPortal(
        <Tooltip
            tooltip="AnimUV+ Texture Tools"
            direction="down"
            alignment="center"
            anchorElRef={buttonRef}
        >
            <IconButton
                ref={buttonRef}
                className={`${toolbarStyles.button} ${styles.toolbarButton}`}
                theme={toolbarTheme}
                src={toolbarIcon}
                selected={selected}
                onSelect={onSelect}
                aria-label="AnimUV+ Texture Tools"
                aria-pressed={selected}
                data-animuv-toolbar-button="true"
                type="button"
            />
        </Tooltip>,
        toolbar,
    ) : null;
};
