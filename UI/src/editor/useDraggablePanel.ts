import { useCallback, useEffect, useLayoutEffect, useRef } from "react";
import type { PanelPosition } from "./editorSettings";

export const useDraggablePanel = (
    setPosition: React.Dispatch<React.SetStateAction<PanelPosition | null>>,
    layoutMode: string,
) => {
    const panelRef = useRef<HTMLDivElement>(null);
    const dragOffsetRef = useRef({ x: 0, y: 0 });
    const stopDragRef = useRef<(() => void) | null>(null);

    useEffect(() => () => {
        stopDragRef.current?.();
    }, []);

    const clampPosition = useCallback((x: number, y: number) => {
        const panel = panelRef.current;
        if (!panel) return { x, y };
        const width = panel.offsetWidth;
        const height = panel.offsetHeight;
        const viewportWidth = window.innerWidth || document.documentElement.clientWidth;
        const viewportHeight = window.innerHeight || document.documentElement.clientHeight;

        if (!viewportWidth || !viewportHeight) {
            return { x: Math.max(0, x), y: Math.max(0, y) };
        }

        return {
            x: Math.max(0, Math.min(x, Math.max(0, viewportWidth - width))),
            y: Math.max(0, Math.min(y, Math.max(0, viewportHeight - height))),
        };
    }, []);

    useLayoutEffect(() => {
        const panel = panelRef.current;
        if (!panel) return;
        const placePanel = () => {
            const width = panel.offsetWidth;
            const height = panel.offsetHeight;
            setPosition(current => {
                const next = clampPosition(
                    current?.x ?? ((window.innerWidth || document.documentElement.clientWidth) - width) * 0.5,
                    current?.y ?? ((window.innerHeight || document.documentElement.clientHeight) - height) * 0.25,
                );
                return current?.x === next.x && current.y === next.y ? current : next;
            });
        };
        placePanel();
        const observer = typeof ResizeObserver === "function" ? new ResizeObserver(placePanel) : null;
        observer?.observe(panel);
        window.addEventListener("resize", placePanel);
        return () => {
            observer?.disconnect();
            window.removeEventListener("resize", placePanel);
        };
    }, [clampPosition, setPosition, layoutMode]);

    const startDrag = useCallback((event: React.MouseEvent<HTMLDivElement>) => {
        const panel = panelRef.current;
        if (!panel || event.button !== 0) {
            return;
        }

        stopDragRef.current?.();
        const rect = panel.getBoundingClientRect();
        setPosition(clampPosition(rect.left, rect.top));
        dragOffsetRef.current = {
            x: event.clientX - rect.left,
            y: event.clientY - rect.top,
        };

        const movePanel = (moveEvent: MouseEvent) => {
            setPosition(clampPosition(
                moveEvent.clientX - dragOffsetRef.current.x,
                moveEvent.clientY - dragOffsetRef.current.y,
            ));
        };
        const stopDrag = () => {
            window.removeEventListener("mousemove", movePanel);
            window.removeEventListener("mouseup", stopDrag);
            stopDragRef.current = null;
        };

        event.preventDefault();
        stopDragRef.current = stopDrag;
        window.addEventListener("mousemove", movePanel);
        window.addEventListener("mouseup", stopDrag);
    }, [clampPosition, setPosition]);

    return { panelRef, startDrag };
};
