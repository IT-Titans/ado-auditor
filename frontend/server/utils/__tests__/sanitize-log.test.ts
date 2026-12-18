import { describe, expect, it } from "vitest";
import { sanitizePath, sanitizeText } from "../sanitize-log";

const ID = "3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c";

describe("sanitizeText", () => {
  it("replaces a GUID in every position", () => {
    expect(sanitizeText(ID, 500)).toBe("{id}");
    expect(sanitizeText(`start ${ID}`, 500)).toBe("start {id}");
    expect(sanitizeText(`${ID} end`, 500)).toBe("{id} end");
    expect(sanitizeText(`a ${ID} b ${ID} c`, 500)).toBe("a {id} b {id} c");
    expect(sanitizeText(`id=${ID};`, 500)).toBe("id={id};");
    expect(sanitizeText(`"${ID}"`, 500)).toBe('"{id}"');
    expect(sanitizeText(`[${ID.toUpperCase()}]`, 500)).toBe("[{id}]");
  });

  it("replaces a GUID written without dashes", () => {
    expect(sanitizeText(`audit ${ID.replaceAll("-", "")}`, 500)).toBe("audit {id}");
  });

  it("leaves a longer run of hexadecimal digits alone", () => {
    const hash = "0123456789abcdef0123456789abcdef01234567";

    expect(sanitizeText(`commit ${hash}`, 500)).toBe(`commit ${hash}`);
  });

  it("reduces an absolute URL to its path and drops query string and fragment", () => {
    expect(
      sanitizeText(`[GET] "https://api.example.com:8080/api/pats?auditId=${ID}&x=1#top": 500`, 500)
    ).toBe('[GET] "/api/pats": 500');
    expect(sanitizeText("see http://localhost:3000", 500)).toBe("see /");
  });

  it("drops the query string of a relative path in text", () => {
    expect(sanitizeText(`fetch /api/users?auditId=${ID}&name=Alice failed`, 500)).toBe(
      "fetch /api/users failed"
    );
  });

  it("keeps the file and the position of a stack frame", () => {
    expect(sanitizeText("at run (file:///app/.output/server/chunks/a.mjs:12:34)", 500)).toBe(
      "at run (/app/.output/server/chunks/a.mjs:12:34)"
    );
  });

  it("replaces the identifier of a user or token in a path", () => {
    expect(sanitizeText("GET /api/users/aad.OGE3ZjFl?auditId=x", 500)).toBe("GET /api/users/{id}");
    expect(sanitizeText("/audit/abc/pats/token-1/more", 500)).toBe("/audit/abc/pats/{id}/more");
  });

  it("cuts to the length and marks the cut", () => {
    const result = sanitizeText("x".repeat(1000), 100);

    expect(result).toHaveLength(100);
    expect(result.endsWith("…")).toBe(true);
    expect(sanitizeText("short", 100)).toBe("short");
  });

  it("replaces a GUID before it is cut, so no piece of it survives", () => {
    const result = sanitizeText(`${"x".repeat(10)}${ID}`, 15);

    expect(result).not.toMatch(/3f2b8c1e/);
  });

  it("keeps line breaks and control characters in the text for the JSON encoding to handle", () => {
    const result = sanitizeText("a\nb\r\nc\u0000d\u001b[31m", 500);

    for (const char of ["\n", "\r", "\u0000", "\u001b"]) {
      expect(JSON.stringify(result)).not.toContain(char);
    }
    expect(JSON.parse(JSON.stringify(result))).toBe(result);
  });
});

describe("sanitizePath", () => {
  it("replaces GUIDs in the path", () => {
    expect(sanitizePath(`/audit/${ID}/users`)).toBe("/audit/{id}/users");
    expect(sanitizePath(`/audit/${ID}`)).toBe("/audit/{id}");
  });

  it("drops the query string and the fragment", () => {
    expect(sanitizePath(`/audit?expired=true&auditId=${ID}`)).toBe("/audit");
    expect(sanitizePath("/docs#section")).toBe("/docs");
  });

  it("reduces an absolute URL to its path", () => {
    expect(sanitizePath(`https://ado-auditor.com/audit/${ID}?a=b`)).toBe("/audit/{id}");
    expect(sanitizePath("https://ado-auditor.com")).toBe("/");
  });

  it("replaces the descriptor of a user", () => {
    expect(sanitizePath(`/audit/${ID}/users/aad.OGE3ZjFl`)).toBe("/audit/{id}/users/{id}");
  });

  it("returns undefined for something that is not a path", () => {
    expect(sanitizePath("not a path")).toBeUndefined();
    expect(sanitizePath("")).toBeUndefined();
  });

  it("cuts a long path", () => {
    expect(sanitizePath(`/${"a".repeat(1000)}`)).toHaveLength(200);
  });
});
