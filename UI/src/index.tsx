import { ModRegistrar } from "cs2/modding";
import { EditorPanel } from "editor/EditorPanel";
import { EditorToolbar } from "editor/EditorToolbar";
import { useEditorSession } from "editor/useEditorSession";

const EditorControls = () => {
    const session = useEditorSession();
    const { isPanelVisible, setPanelVisible } = session;

    return (
        <>
            <EditorToolbar selected={isPanelVisible} onSelect={() => setPanelVisible(!isPanelVisible)} />
            {isPanelVisible ? (
                <EditorPanel session={session} />
            ) : null}
        </>
    );
};

const register: ModRegistrar = (moduleRegistry) => {
    moduleRegistry.append("Editor", EditorControls);
}

export default register;
