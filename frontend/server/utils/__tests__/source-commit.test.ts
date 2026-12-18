import { describe, expect, it } from "vitest";
import { resolveSourceCommit } from "../source-commit";

const FULL = "0123456789abcdef0123456789abcdef01234567";

describe("resolveSourceCommit", () => {
  it("returns a full commit hash as it is", () => {
    expect(resolveSourceCommit(FULL)).toBe(FULL);
  });

  it("accepts an abbreviated hash", () => {
    expect(resolveSourceCommit("abcdef0")).toBe("abcdef0");
  });

  it("trims the value and lower-cases it", () => {
    expect(resolveSourceCommit(`  ${FULL.toUpperCase()}\n`)).toBe(FULL);
  });

  it.each([
    ["an empty value, as a build without the argument leaves it", ""],
    ["blanks only", "   "],
    ["a hash that is too short", "abcdef"],
    ["a hash that is too long", "a".repeat(65)],
    ["a placeholder the pipeline did not substitute", "$(Build.SourceVersion)"],
    ["a hash followed by more text", `${FULL} and more`],
    ["something that is not hexadecimal", "not-a-commit"],
  ])("returns null for %s", (_name, value) => {
    expect(resolveSourceCommit(value)).toBeNull();
  });

  it.each([[undefined], [null], [42], [{}]])(
    "returns null for %j, which is not a string",
    (value) => {
      expect(resolveSourceCommit(value)).toBeNull();
    }
  );
});
