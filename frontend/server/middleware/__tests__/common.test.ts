import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

type Handler = (event: unknown) => void;

describe("server access log middleware", () => {
  let handler: Handler;

  beforeEach(async () => {
    vi.stubGlobal("defineEventHandler", (fn: Handler) => fn);
    vi.resetModules();
    handler = (await import("../01.common")).default as unknown as Handler;
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it("logs method, url, status and duration once the response finished", async () => {
    const log = vi.spyOn(console, "log").mockImplementation(() => {});
    let onFinish: () => void = () => {};
    const res = {
      statusCode: 204,
      on: vi.fn((_: string, cb: () => void) => {
        onFinish = cb;
      }),
    };

    // res.on returns the response, not a promise, so the handler has nothing to wait for.
    expect(handler({ node: { req: { method: "GET", url: "/api/x" }, res } })).toBeUndefined();
    expect(res.on).toHaveBeenCalledWith("finish", expect.any(Function));
    expect(log).not.toHaveBeenCalled();

    onFinish();
    expect(log).toHaveBeenCalledTimes(1);
    expect(log.mock.calls[0]?.[0]).toMatch(/^\[.+\] GET \/api\/x 204 - \d+ms$/);
  });

  function logLineFor(url: string | undefined, statusCode: number): string {
    const log = vi.spyOn(console, "log").mockImplementation(() => {});
    let onFinish: () => void = () => {};
    const res = {
      statusCode,
      on: vi.fn((_: string, cb: () => void) => {
        onFinish = cb;
      }),
    };

    handler({ node: { req: { method: "GET", url }, res } });
    onFinish();

    return String(log.mock.calls[0]?.[0]);
  }

  it.each([
    ["/api/audit/3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c", "/api/audit/{id}"],
    ["/api/reports?auditId=3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c", "/api/reports"],
    [
      "/audit/3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c/users/aad.OGE3ZjFl?tab=1",
      "/audit/{id}/users/{id}",
    ],
    ["/docs/pat-generation", "/docs/pat-generation"],
  ])("writes %s as %s, without the audit id, the user and the query", (url, written) => {
    const line = logLineFor(url, 200);

    expect(line).toContain(` GET ${written} 200 - `);
    expect(line).not.toContain("3f2b8c1e");
    expect(line).not.toContain("aad.");
    expect(line).not.toContain("?");
  });

  it("writes a dash when the request has no address", () => {
    expect(logLineFor(undefined, 400)).toContain(" GET - 400 - ");
  });
});
