import { getModule } from "cs2/modding";
import styles from "./EditorPanel.module.scss";
const editorTheme = getModule("game-ui/editor/themes/editor-dropdown.module.scss", "classes");
const basePopup = getModule("game-ui/common/input/dropdown/dropdown.module.scss", "classes").dropdownPopup;
const theme = {
    dropdownPopup: [basePopup, styles.dropdownPopup].join(" "),
    dropdownToggle: [editorTheme.dropdownToggle, styles.dropdownButton].join(" "),
    dropdownMenu: [editorTheme.dropdownMenu, styles.dropdownMenu].join(" "),
    dropdownItem: [editorTheme.dropdownItem, styles.dropdownOption].join(" "),
};

type Option<T extends string> = { value: T; label: string };

function nativeItem<T extends string>({ value, label }: Option<T>) {
    return {
        value,
        displayName: { __Type: "Game.UI.Localization.LocalizedString", id: null, value: label, args: null },
    };
}

type FieldProps<T extends string> = {
    value: T;
    onChange: (value: T) => void;
    disabled: boolean;
};

const EditorDropdownField: <T extends string>(props: FieldProps<T> & {
    items: ReturnType<typeof nativeItem<T>>[];
    theme: typeof theme;
}) => JSX.Element = getModule("game-ui/editor/widgets/fields/dropdown-field.tsx", "DropdownField");

export function Dropdown<T extends string>({ options, ...props }: FieldProps<T> & { options: Option<T>[] }) {
    return <EditorDropdownField {...props} items={options.map(nativeItem)} theme={theme} />;
}
