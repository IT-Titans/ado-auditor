import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { createError } from "h3";
import { isUnhandledServerError, logServerError, statusOf } from "../server-error";

const lines: Record<string, unknown>[] = [];

beforeEach(() => {
  lines.length = 0;
  vi.stubGlobal("useRuntimeConfig", () => ({ sourceCommit: "" }));
  vi.spyOn(process.stdout, "write").mockImplementation((chunk: string | Uint8Array) => {
    lines.push(JSON.parse(String(chunk)));
    return true;
  });
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.resetModules();
});

describe("statusOf", () => {
  it("reads statusCode of an h3 error and status of a fetch error", () => {
    expect(statusOf(createError({ statusCode: 410 }))).toBe(410);
    expect(statusOf(Object.assign(new Error("x"), { status: 429 }))).toBe(429);
  });

  it("returns undefined when there is no numeric status", () => {
    expect(statusOf(new Error("x"))).toBeUndefined();
    expect(statusOf("text")).toBeUndefined();
    expect(statusOf(null)).toBeUndefined();
    expect(statusOf({ statusCode: "500" })).toBeUndefined();
    expect(statusOf({ statusCode: Number.NaN })).toBeUndefined();
  });
});

describe("isUnhandledServerError", () => {
  it.each([400, 401, 404, 410, 429, 499])("does not count status %i", (statusCode) => {
    expect(isUnhandledServerError(createError({ statusCode }))).toBe(false);
  });

  it.each([500, 502, 503, 504])("counts status %i", (statusCode) => {
    expect(isUnhandledServerError(createError({ statusCode }))).toBe(true);
  });

  it("counts an error without a status", () => {
    expect(isUnhandledServerError(new TypeError("x is not a function"))).toBe(true);
    expect(isUnhandledServerError("thrown string")).toBe(true);
  });
});

describe("logServerError", () => {
  it("writes a line with the message, stack, path without query and status", () => {
    const error = createError({ statusCode: 500, message: "Proxy error" });

    logServerError(error, { event: { path: "/api/pats?auditId=abc" }, tags: ["request"] });

    expect(lines).toHaveLength(1);
    expect(lines[0]).toMatchObject({
      level: "error",
      source: "nuxt-server",
      message: "Proxy error",
      path: "/api/pats",
      status: 500,
    });
    expect(lines[0]!.stack).toEqual(expect.stringContaining("Proxy error"));
  });

  it("writes a line for an error without a status, a request or a stack", () => {
    logServerError("plain text");

    expect(lines).toHaveLength(1);
    expect(lines[0]).toMatchObject({ source: "nuxt-server", message: "plain text" });
    expect(lines[0]).not.toHaveProperty("status");
    expect(lines[0]).not.toHaveProperty("path");
    expect(lines[0]).not.toHaveProperty("stack");
  });

  it("writes nothing for an expected client error", () => {
    logServerError(createError({ statusCode: 410, message: "Audit not found or expired" }), {
      event: { path: "/api/audit/x" },
    });
    logServerError(createError({ statusCode: 404 }));

    expect(lines).toEqual([]);
  });

  it("never writes the data of an error", () => {
    logServerError(createError({ statusCode: 500, message: "x", data: { body: "secret-token" } }));

    expect(JSON.stringify(lines)).not.toContain("secret-token");
  });
});

describe("the Nitro plugin", () => {
  it("registers logServerError on the hook error", async () => {
    const hook = vi.fn();
    vi.stubGlobal("defineNitroPlugin", (plugin: unknown) => plugin);
    const plugin = (await import("../../plugins/error-log")).default as unknown as (app: {
      hooks: { hook: typeof hook };
    }) => void;

    plugin({ hooks: { hook } });

    expect(hook).toHaveBeenCalledTimes(1);
    expect(hook.mock.calls[0]![0]).toBe("error");

    const handler = hook.mock.calls[0]![1] as (error: unknown, context: unknown) => void;
    handler(new Error("render failed"), { event: { path: "/audit/x" } });
    handler(createError({ statusCode: 404 }), {});

    expect(lines).toHaveLength(1);
    expect(lines[0]).toMatchObject({ message: "render failed", path: "/audit/x" });
  });
});
