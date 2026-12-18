import { describe, expect, it } from "vitest";
import { ORGANIZATION_NAME_MESSAGE, ORGANIZATION_NAME_PATTERN } from "../organization-name";

describe("ORGANIZATION_NAME_PATTERN", () => {
  it.each([
    "contoso-dev",
    "contoso",
    "a",
    "7",
    "A1",
    "a-b",
    "a--b",
    "1-2-3",
    "a".repeat(49),
    `a${"-".repeat(47)}b`,
  ])("accepts %j", (name) => {
    expect(ORGANIZATION_NAME_PATTERN.test(name)).toBe(true);
  });

  it.each([
    ["a path separator", "a/b"],
    ["a backslash", "a\\b"],
    ["a space", "a b"],
    ["a leading space", " contoso"],
    ["a trailing space", "contoso "],
    ["a leading hyphen", "-a"],
    ["a trailing hyphen", "a-"],
    ["only a hyphen", "-"],
    ["50 characters", "a".repeat(50)],
    ["a non-ASCII letter", "contosä"],
    ["a non-ASCII letter at the start", "äcontoso"],
    ["a Unicode digit", "contoso\u0663"],
    ["a fullwidth letter", "contoso\uFF21"],
    ["a trailing line feed", "contoso\n"],
    ["a line feed in the middle", "con\ntoso"],
    ["an underscore", "con_toso"],
    ["a dot", "contoso.dev"],
    ["dots only", ".."],
    ["a query string", "contoso?x=1"],
    ["a fragment", "contoso#x"],
    ["an at sign", "user@contoso"],
    ["an empty string", ""],
  ])("rejects %s", (_description, name) => {
    expect(ORGANIZATION_NAME_PATTERN.test(name)).toBe(false);
  });

  it("is not stateful between calls", () => {
    expect(ORGANIZATION_NAME_PATTERN.global).toBe(false);
    expect(ORGANIZATION_NAME_PATTERN.test("contoso")).toBe(true);
    expect(ORGANIZATION_NAME_PATTERN.test("contoso")).toBe(true);
  });

  it("tells the user which characters are allowed", () => {
    expect(ORGANIZATION_NAME_MESSAGE).toContain("letters A-Z, digits and hyphens");
    expect(ORGANIZATION_NAME_MESSAGE).toContain("49 characters");
  });
});
