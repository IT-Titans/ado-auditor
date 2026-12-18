import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { resolveSourceCommit } from "../../utils/source-commit";

type Handler = (event: unknown) => Promise<unknown>;
type FetchOptions = {
  headers?: Record<string, string>;
  timeout?: number;
  retry?: number | false;
};

const COMMIT = "0123456789abcdef0123456789abcdef01234567";
const BACKEND_COMMIT = "fedcba9876543210fedcba9876543210fedcba98";
const BACKEND_HEADERS = {
  "x-adoauditor-client-address": "203.0.113.7",
  "x-adoauditor-proxy-key": "key",
};

const event = { path: "/api/version?x=1" };

const config = { apiUrl: "https://api.example.com", sourceCommit: COMMIT };
const useRuntimeConfig = vi.fn(() => config);
const setResponseHeader = vi.fn();
const fetchMock = vi.fn();
const getBackendHeaders = vi.fn((_event: unknown) => BACKEND_HEADERS);

async function load(): Promise<Handler> {
  vi.resetModules();
  const mod = await import("../version.get");
  return mod.default as Handler;
}

beforeEach(() => {
  vi.stubGlobal("defineEventHandler", (fn: Handler) => fn);
  vi.stubGlobal("useRuntimeConfig", useRuntimeConfig);
  vi.stubGlobal("setResponseHeader", setResponseHeader);
  vi.stubGlobal("resolveSourceCommit", resolveSourceCommit);
  vi.stubGlobal("getBackendHeaders", getBackendHeaders);
  vi.stubGlobal("$fetch", fetchMock);
  vi.spyOn(console, "warn").mockImplementation(() => {});
  useRuntimeConfig.mockReturnValue({ ...config });
  setResponseHeader.mockReset();
  fetchMock.mockReset();
  getBackendHeaders.mockClear();
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("version route", () => {
  it("reports its own commit together with the answer of the backend", async () => {
    fetchMock.mockResolvedValue({ version: "1.6.0", commit: BACKEND_COMMIT });
    const handler = await load();

    await expect(handler(event)).resolves.toEqual({
      frontend: { commit: COMMIT },
      backend: { version: "1.6.0", commit: BACKEND_COMMIT },
    });
  });

  it("asks the version route of the backend, without the query of the visitor", async () => {
    fetchMock.mockResolvedValue({ version: "1.6.0", commit: null });
    const handler = await load();

    await handler(event);

    const [target, options] = fetchMock.mock.calls[0] as [string, FetchOptions];
    expect(target).toBe("https://api.example.com/api/version");
    expect(options.headers).toEqual(BACKEND_HEADERS);
    expect(getBackendHeaders).toHaveBeenCalledWith(event);
  });

  it("does not wait for retries or for a backend that does not answer", async () => {
    fetchMock.mockResolvedValue({ version: "1.6.0", commit: null });
    const handler = await load();

    await handler(event);

    const [, options] = fetchMock.mock.calls[0] as [string, FetchOptions];
    expect(options.retry).toBe(0);
    expect(options.timeout).toBe(3000);
  });

  it("is not cached by intermediaries", async () => {
    fetchMock.mockResolvedValue({ version: "1.6.0", commit: null });
    const handler = await load();

    await handler(event);

    expect(setResponseHeader).toHaveBeenCalledWith(event, "Cache-Control", "no-store");
  });

  it("passes on a backend without a commit as null", async () => {
    fetchMock.mockResolvedValue({ version: "1.6.0", commit: null });
    const handler = await load();

    await expect(handler(event)).resolves.toMatchObject({
      backend: { version: "1.6.0", commit: null },
    });
  });

  it("reports null for its own commit when the build had none", async () => {
    useRuntimeConfig.mockReturnValue({ ...config, sourceCommit: "" });
    fetchMock.mockResolvedValue({ version: "1.6.0", commit: null });
    const handler = await load();

    await expect(handler(event)).resolves.toMatchObject({ frontend: { commit: null } });
  });

  it("still answers with its own commit and backend null when the backend fails", async () => {
    fetchMock.mockRejectedValue(new Error("connect ECONNREFUSED"));
    const handler = await load();

    await expect(handler(event)).resolves.toEqual({
      frontend: { commit: COMMIT },
      backend: null,
    });
    expect(console.warn).toHaveBeenCalledWith(
      "The backend version is not available:",
      "connect ECONNREFUSED"
    );
  });

  it("logs a failure that is not an Error as it is", async () => {
    fetchMock.mockRejectedValue("gone");
    const handler = await load();

    await expect(handler(event)).resolves.toMatchObject({ backend: null });
    expect(console.warn).toHaveBeenCalledWith(
      "The backend version is not available:",
      "gone"
    );
  });

  it("answers with backend null without calling anything when no backend is configured", async () => {
    useRuntimeConfig.mockReturnValue({ ...config, apiUrl: "" });
    const handler = await load();

    await expect(handler(event)).resolves.toEqual({
      frontend: { commit: COMMIT },
      backend: null,
    });
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    ["a page instead of JSON", "<html>sign in</html>"],
    ["null", null],
    ["an object without a version", { commit: BACKEND_COMMIT }],
    ["an object with an empty version", { version: "" }],
    ["an object with a version that is not text", { version: 6 }],
  ])("reports backend null for %s", async (_name, answer) => {
    fetchMock.mockResolvedValue(answer);
    const handler = await load();

    await expect(handler(event)).resolves.toMatchObject({ backend: null });
  });

  it("passes on nothing but version and commit of the backend", async () => {
    fetchMock.mockResolvedValue({
      version: "1.6.0",
      commit: BACKEND_COMMIT,
      machine: "worker-1",
    });
    const handler = await load();

    const answer = (await handler(event)) as { backend: Record<string, unknown> };

    expect(Object.keys(answer.backend)).toEqual(["version", "commit"]);
  });
});
