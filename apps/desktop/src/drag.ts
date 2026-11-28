import { useEffect, useRef, useState } from 'react';

export type Panel = 'save' | 'bank';
export type Held = { from: Panel; key: string; x: number; y: number; moved: boolean };

/**
 * Dragging with pointer events: one path for mouse, pen and touch. Native HTML drag-and-drop
 * proved unreliable in the macOS webview and does not exist for touch.
 */
export function useSlotDrag(onDrop: (from: Panel, key: string, to: Panel, slot: number | undefined) => void) {
  const held = useRef<Held | null>(null);
  const dragged = useRef(false);
  const drop = useRef(onDrop);
  drop.current = onDrop;
  const [ghost, setGhost] = useState<Held | null>(null);

  useEffect(() => {
    const move = (e: PointerEvent) => {
      const h = held.current;
      if (!h) return;
      const moved = h.moved || Math.hypot(e.clientX - h.x, e.clientY - h.y) > 6;
      held.current = { ...h, moved };
      if (moved) setGhost({ ...h, moved, x: e.clientX, y: e.clientY });
    };
    const up = (e: PointerEvent) => {
      const h = held.current;
      held.current = null;
      setGhost(null);
      if (!h?.moved && !(h && Math.hypot(e.clientX - h.x, e.clientY - h.y) > 6)) return;
      dragged.current = true; // the click that follows a drag is not a selection
      setTimeout(() => { dragged.current = false; }, 0);
      const target = (document.elementFromPoint?.(e.clientX, e.clientY) ?? e.target) as HTMLElement;
      const panel = target.closest<HTMLElement>('[data-panel]')?.dataset.panel as Panel | undefined;
      const slot = target.closest<HTMLElement>('[data-slot]')?.dataset.slot;
      if (panel && panel !== h.from) drop.current(h.from, h.key, panel, slot === undefined ? undefined : Number(slot));
    };
    const cancel = () => { held.current = null; setGhost(null); };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
    window.addEventListener('pointercancel', cancel);
    return () => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
      window.removeEventListener('pointercancel', cancel);
    };
  }, []);

  return {
    ghost,
    grab: (from: Panel, key: string) => (e: { button: number; clientX: number; clientY: number }) => {
      if (e.button === 0) held.current = { from, key, x: e.clientX, y: e.clientY, moved: false };
    },
    wasDrag: () => dragged.current,
  };
}
