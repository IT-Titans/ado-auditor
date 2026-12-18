import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { writeLog } from "../write-log";

const COMMIT = "0123456789abcdef0123456789abcdef01234567";
const ID = "3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c";

let written: string[];

function lastLine(): Record<string, unknown> {
  expect(written).toHaveLength(1);
  const text = written[0]!;

  expect(text.endsWith("\n")).toBe(true);
  expect(text.slice(0, -1)).not.toMatch(/[\n\r]/);

  return JSON.parse(text);
}

beforeEach(() => {
  written = [];
  vi.useFakeTimers();
  vi.setSystemTime(new Date("2026-12-18T10:20:30.456Z"));
  vi.stubGlobal("useRuntimeConfig", () => ({ sourceCommit: COMMIT }));
  vi.spyOn(process.stdout, "write").mockImplementation((chunk: string | Uint8Array) => {
    written.push(String(chunk));
    return true;
  });
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("writeLog", () => {
  it("writes one line of JSON with the fixed fields in a fixed order", () => {
    writeLog({
      level: "error",
      source: "nuxt-server",
      message: "boom",
      stack: "Error: boom\n    at a (/app/a.mjs:1:1)",
      path: "/api/pats",
      status: 500,
    });

    const line = lastLine();

    expect(Object.keys(line)).toEqual([
      "time",
      "level",
      "source",
      "message",
      "stack",
      "path",
      "status",
      "commit",
    ]);
    expect(line).toEqual({
      time: "2026-12-18T10:20:30.456Z",
      level: "error",
      source: "nuxt-server",
      message: "boom",
      stack: "Error: boom\n    at a (/app/a.mjs:1:1)",
      path: "/api/pats",
      status: 500,
      commit: COMMIT,
    });
  });

  it("leaves out stack, path and status when there are none, and reports an unknown commit as null", () => {
    vi.stubGlobal("useRuntimeConfig", () => ({ sourceCommit: "" }));

    writeLog({ level: "warn", source: "browser", message: "x" });

    expect(lastLine()).toEqual({
      time: "2026-12-18T10:20:30.456Z",
      level: "warn",
      source: "browser",
      message: "x",
      commit: null,
    });
  });

  it("sanitises every field", () => {
    writeLog({
      level: "error",
      source: "browser",
      message: `[GET] "https://x.example/api/audit/${ID}?auditId=${ID}": 410`,
      stack: `at https://x.example/_nuxt/a.js?v=1:1:1 for ${ID}`,
      path: `/audit/${ID}?x=1`,
    });

    const line = lastLine();

    expect(JSON.stringify(line)).not.toContain(ID);
    expect(line.message).toBe('[GET] "/api/audit/{id}": 410');
    expect(line.path).toBe("/audit/{id}");
  });

  it("leaves out a path that is not a path", () => {
    writeLog({ level: "error", source: "browser", message: "x", path: "something else" });

    expect(lastLine()).not.toHaveProperty("path");
  });

  it("caps the length of message and stack", () => {
    writeLog({
      level: "error",
      source: "browser",
      message: "m".repeat(5000),
      stack: "s".repeat(50_000),
    });

    const line = lastLine();

    expect((line.message as string).length).toBe(500);
    expect((line.stack as string).length).toBe(4000);
  });

  it("keeps line breaks, control characters and line separators inside the one line", () => {
    writeLog({
      level: "error",
      source: "browser",
      message: "a\nb\r\nc\u0000d\u001be\u2028f\u2029g",
      stack: "x\ny",
    });

    const text = written[0]!;

    expect(text.split("\n")).toHaveLength(2);
    for (const char of ["\r", "\u0000", "\u001b", "\u2028", "\u2029"]) {
      expect(text).not.toContain(char);
    }
    expect(lastLine().message).toBe("a\nb\r\nc\u0000d\u001be\u2028f\u2029g");
  });

  it("drops a status that is not an HTTP status", () => {
    writeLog({ level: "error", source: "nuxt-server", message: "x", status: 42 });

    expect(lastLine()).not.toHaveProperty("status");
  });

  it("writes only the fields it knows, whatever it is given", () => {
    writeLog({
      level: "error",
      source: "browser",
      message: "x",
      ...({ headers: { cookie: "secret" }, ip: "203.0.113.7", body: "token" } as object),
    });

    expect(Object.keys(lastLine()).sort()).toEqual(["commit", "level", "message", "source", "time"]);
  });

  it("does not throw when writing fails", () => {
    vi.spyOn(process.stdout, "write").mockImplementation(() => {
      throw new Error("closed");
    });

    expect(() => writeLog({ level: "error", source: "browser", message: "x" })).not.toThrow();
  });
});
