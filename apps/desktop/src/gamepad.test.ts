import { describe, expect, it } from "vitest";
import { findDirectionalTarget, gamepadDirection } from "./gamepad";

const rect = (left: number, top: number) => ({
  left,
  top,
  width: 40,
  height: 40,
});
describe("Steam Input navigation", () => {
  it("chooses the nearest spatial target in each direction", () => {
    const grid = [rect(0, 0), rect(50, 0), rect(0, 50), rect(50, 50)];
    expect(findDirectionalTarget(grid, 0, "right")).toBe(1);
    expect(findDirectionalTarget(grid, 0, "down")).toBe(2);
    expect(findDirectionalTarget(grid, 3, "left")).toBe(2);
    expect(findDirectionalTarget(grid, 3, "up")).toBe(1);
    expect(findDirectionalTarget(grid, 0, "left")).toBe(-1);
  });
  it("maps standard D-pad and left-stick axes", () => {
    const buttons = Array(16).fill(false);
    buttons[15] = true;
    expect(gamepadDirection(buttons, [0, 0])).toBe("right");
    expect(gamepadDirection(Array(16).fill(false), [-0.7, 0])).toBe("left");
    expect(gamepadDirection(Array(16).fill(false), [0, 0])).toBeNull();
  });
});

describe("Steam Desktop Mode keys", () => {
  it("moves with arrow keys but leaves text fields and lists their own", async () => {
    const { keyDirection } = await import("./gamepad");
    const button = document.createElement("button");
    const search = document.createElement("input");
    const box = document.createElement("input");
    box.type = "checkbox";
    expect(keyDirection("ArrowDown", button)).toBe("down");
    expect(keyDirection("ArrowLeft", box)).toBe("left");
    expect(keyDirection("ArrowLeft", search)).toBeNull();
    expect(keyDirection("ArrowUp", document.createElement("select"))).toBeNull();
    expect(keyDirection("a", button)).toBeNull();
  });
});
