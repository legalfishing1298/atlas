import { useEffect } from "react";
import { onNativeGamepad, type NativePad } from "./api";

export type Direction = "up" | "down" | "left" | "right";
export type NavigationRect = {
  left: number;
  top: number;
  width: number;
  height: number;
};

const center = (rect: NavigationRect) => ({
  x: rect.left + rect.width / 2,
  y: rect.top + rect.height / 2,
});

export function findDirectionalTarget(
  rects: readonly NavigationRect[],
  current: number,
  direction: Direction,
): number {
  if (!rects.length) return -1;
  if (current < 0 || current >= rects.length) return 0;
  const origin = center(rects[current]);
  let best = -1;
  let bestScore = Number.POSITIVE_INFINITY;
  rects.forEach((rect, index) => {
    if (index === current) return;
    const target = center(rect);
    const dx = target.x - origin.x;
    const dy = target.y - origin.y;
    const primary =
      direction === "left"
        ? -dx
        : direction === "right"
          ? dx
          : direction === "up"
            ? -dy
            : dy;
    if (primary <= 2) return;
    const secondary =
      direction === "left" || direction === "right"
        ? Math.abs(dy)
        : Math.abs(dx);
    const score = primary + secondary * 2.4;
    if (score < bestScore) {
      best = index;
      bestScore = score;
    }
  });
  return best;
}

export function gamepadDirection(
  buttons: readonly boolean[],
  axes: readonly number[],
): Direction | null {
  if (buttons[12] || (axes[1] ?? 0) < -0.55) return "up";
  if (buttons[13] || (axes[1] ?? 0) > 0.55) return "down";
  if (buttons[14] || (axes[0] ?? 0) < -0.55) return "left";
  if (buttons[15] || (axes[0] ?? 0) > 0.55) return "right";
  return null;
}

const selector =
  "button:not(:disabled), input:not(:disabled), select:not(:disabled), summary, [tabindex]:not([tabindex='-1'])";
function focusableElements(): HTMLElement[] {
  // An open dialog keeps focus inside itself.
  const scope: ParentNode = document.querySelector("dialog[open]") ?? document;
  return [...scope.querySelectorAll<HTMLElement>(selector)].filter(
    (element) => {
      const rect = element.getBoundingClientRect();
      const style = getComputedStyle(element);
      return (
        rect.width > 1 &&
        rect.height > 0 &&
        style.visibility !== "hidden" &&
        style.display !== "none"
      );
    },
  );
}
function moveFocus(direction: Direction) {
  const elements = focusableElements();
  const current = elements.indexOf(document.activeElement as HTMLElement);
  const target = findDirectionalTarget(
    elements.map((element) => element.getBoundingClientRect()),
    current,
    direction,
  );
  if (target >= 0) {
    elements[target].focus({ preventScroll: true });
    elements[target].scrollIntoView({ block: "nearest", inline: "nearest" });
  }
}
function goBack() {
  const dialog = document.querySelector("dialog[open]");
  const target =
    dialog?.querySelector<HTMLElement>(
      "[data-gamepad-back], button[aria-label*='Cancel'], button[aria-label*='Close'], button[type='button']",
    ) ?? document.querySelector<HTMLElement>("[data-gamepad-back]");
  target?.click();
}

/** Steam's Desktop Mode layout sends the D-pad as arrow keys (and A as Enter, B as Escape). */
export function keyDirection(key: string, target: EventTarget | null): Direction | null {
  const direction = ({ ArrowUp: "up", ArrowDown: "down", ArrowLeft: "left", ArrowRight: "right" } as const)[key as "ArrowUp"];
  if (!direction) return null;
  // Text fields, lists and sliders keep their own arrow keys.
  const element = target instanceof HTMLElement ? target : null;
  if (element && (element.isContentEditable || element.matches("textarea, select, input:not([type=button]):not([type=checkbox]):not([type=radio]):not([type=submit])"))) return null;
  return direction;
}

export function useGamepadNavigation() {
  useEffect(() => {
    let frame = 0;
    let native: NativePad | null = null;
    let stopNative: (() => void) | null = null;
    let stopped = false;
    void onNativeGamepad((pad) => { native = pad; }).then((stop) => { if (stopped) stop(); else stopNative = stop; });
    const onKey = (event: KeyboardEvent) => {
      if (document.documentElement.dataset.playing || event.altKey || event.ctrlKey || event.metaKey) return;
      const direction = keyDirection(event.key, event.target);
      if (direction) {
        event.preventDefault();
        moveFocus(direction);
      } else if (event.key === "Escape" && !document.querySelector("dialog[open]")) {
        // An open dialog closes itself on Escape.
        goBack();
      }
    };
    window.addEventListener("keydown", onKey);
    let priorDirection: Direction | null = null;
    let priorAccept = false;
    let priorBack = false;
    let priorTab = 0;
    let repeatedAt = 0;
    const resetInput = () => {
      document.documentElement.dataset.input = "pointer";
    };
    window.addEventListener("pointerdown", resetInput);
    const poll = (time: number) => {
      const web = "getGamepads" in navigator ? [...navigator.getGamepads()].find(Boolean) : undefined;
      // The host's reading is used only when the webview sees no controller, and only while Atlas has focus.
      const pad = web ?? (native && document.hasFocus()
        ? { buttons: native.buttons.map((pressed) => ({ pressed })), axes: native.axes }
        : undefined);
      // While a game runs, its controller input must not also drive Atlas.
      if (pad && !document.documentElement.dataset.playing) {
        // Shoulder buttons move between the top tabs.
        const tab = pad.buttons[4]?.pressed ? -1 : pad.buttons[5]?.pressed ? 1 : 0;
        if (tab && tab !== priorTab && !document.querySelector("dialog[open]")) {
          document.documentElement.dataset.input = "gamepad";
          window.dispatchEvent(new CustomEvent("atlas:tab", { detail: tab }));
        }
        priorTab = tab;
        const buttons = pad.buttons.map((button) => button.pressed);
        const direction = gamepadDirection(buttons, pad.axes);
        const repeated =
          direction && direction === priorDirection && time >= repeatedAt;
        if (direction && (direction !== priorDirection || repeated)) {
          document.documentElement.dataset.input = "gamepad";
          moveFocus(direction);
          repeatedAt = time + (direction === priorDirection ? 105 : 320);
        }
        const accept = buttons[0] ?? false;
        if (accept && !priorAccept) {
          document.documentElement.dataset.input = "gamepad";
          const active = document.activeElement as HTMLElement | null;
          if (active && active !== document.body) active.click();
          else focusableElements()[0]?.focus();
        }
        const back = buttons[1] ?? false;
        if (back && !priorBack) {
          document.documentElement.dataset.input = "gamepad";
          goBack();
        }
        priorDirection = direction;
        priorAccept = accept;
        priorBack = back;
      } else {
        priorDirection = null;
        priorAccept = false;
        priorBack = false;
      }
      frame = requestAnimationFrame(poll);
    };
    frame = requestAnimationFrame(poll);
    return () => {
      cancelAnimationFrame(frame);
      stopped = true;
      stopNative?.();
      window.removeEventListener("keydown", onKey);
      window.removeEventListener("pointerdown", resetInput);
      delete document.documentElement.dataset.input;
    };
  }, []);
}
