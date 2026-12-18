import { describe, expect, it } from "vitest";
import { createWindowLimit } from "../window-limit";

describe("createWindowLimit", () => {
  it("allows the limit within a window and refuses the rest", () => {
    let now = 0;
    const limit = createWindowLimit(3, 1000, () => now);

    expect([1, 2, 3, 4, 5].map(() => limit.tryTake())).toEqual([true, true, true, false, false]);

    now = 999;
    expect(limit.tryTake()).toBe(false);
  });

  it("starts a new window once the old one has run out", () => {
    let now = 0;
    const limit = createWindowLimit(1, 1000, () => now);

    expect(limit.tryTake()).toBe(true);
    expect(limit.tryTake()).toBe(false);

    now = 1000;
    expect(limit.tryTake()).toBe(true);
    expect(limit.tryTake()).toBe(false);
  });

  it("uses the real clock by default", () => {
    expect(createWindowLimit(1, 60_000).tryTake()).toBe(true);
  });
});
