import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

type Handler = (event: unknown) => unknown;

const setResponseHeader = vi.fn();
const getProxiedUrl = vi.fn();
const fetchMock = vi.fn();

async function load(): Promise<Handler> {
  vi.resetModules();
  const mod = await import("../healthz.get");
  return mod.default as Handler;
}

beforeEach(() => {
  vi.stubGlobal("defineEventHandler", (fn: Handler) => fn);
  vi.stubGlobal("setResponseHeader", setResponseHeader);
  // Stand-ins for everything that reaches the backend. None of them may be used.
  vi.stubGlobal("getProxiedUrl", getProxiedUrl);
  vi.stubGlobal("$fetch", fetchMock);
  vi.stubGlobal("proxyRequest", fetchMock);
  setResponseHeader.mockReset();
  getProxiedUrl.mockReset();
  fetchMock.mockReset();
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("health route", () => {
  const event = { path: "/healthz" };

  it("reports a healthy server", async () => {
    const handler = await load();

    expect(handler(event)).toEqual({ status: "healthy" });
  });

  it("is not cached by intermediaries", async () => {
    const handler = await load();

    handler(event);

    expect(setResponseHeader).toHaveBeenCalledWith(event, "Cache-Control", "no-store");
  });

  it("does not call the backend", async () => {
    const handler = await load();

    handler(event);

    expect(getProxiedUrl).not.toHaveBeenCalled();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("answers without any runtime configuration", async () => {
    // No stub for useRuntimeConfig: reading it would throw.
    const handler = await load();

    expect(() => handler(event)).not.toThrow();
  });
});
