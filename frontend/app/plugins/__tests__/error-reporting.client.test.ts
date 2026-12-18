import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { mockNuxtImport } from "@nuxt/test-utils/runtime";
import plugin from "../error-reporting.client";

const { useRuntimeConfigMock, fetchMock } = vi.hoisted(() => ({
  useRuntimeConfigMock: vi.fn(),
  fetchMock: vi.fn(),
}));

// Nuxt reads the runtime config and uses $fetch itself while it starts, after these mocks
// are registered, so both hand over to the real ones until a test replaces them.
mockNuxtImport("useRuntimeConfig", (original) =>
  useRuntimeConfigMock.mockImplementation(original as typeof useRuntimeConfig)
);
mockNuxtImport("$fetch", (original) => fetchMock.mockImplementation(original as typeof $fetch));

type Listener = (event: unknown) => void;

const flush = () => new Promise((resolve) => setTimeout(resolve, 0));

let listeners: Record<string, Listener>;
let hooks: Record<string, Listener>;
const nuxtApp = {
  hook: (name: string, callback: Listener) => {
    hooks[name] = callback;
  },
};

function install(errorReporting: unknown) {
  useRuntimeConfigMock.mockReturnValue({ public: { errorReporting } });
  (plugin as unknown as (app: typeof nuxtApp) => void)(nuxtApp);
}

beforeEach(() => {
  listeners = {};
  hooks = {};
  fetchMock.mockReset();
  fetchMock.mockResolvedValue(undefined);
  vi.spyOn(window, "addEventListener").mockImplementation(((type: string, listener: Listener) => {
    listeners[type] = listener;
  }) as typeof window.addEventListener);
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("error reporting plugin", () => {
  it.each([[false], [undefined], ["true"]])("registers nothing when the flag is %j", async (flag) => {
    install(flag);

    expect(hooks).toEqual({});
    expect(listeners).toEqual({});
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("registers the hook and both window listeners when the flag is on", () => {
    install(true);

    expect(Object.keys(hooks)).toEqual(["vue:error"]);
    expect(Object.keys(listeners).sort()).toEqual(["error", "unhandledrejection"]);
  });

  it("reports the three kinds of error to the route with message, stack and path only", async () => {
    install(true);

    hooks["vue:error"]!(new Error("from vue"));
    listeners.error!({ error: new Error("from window"), message: "ignored" });
    listeners.unhandledrejection!({ reason: new Error("from promise") });
    await flush();

    expect(fetchMock).toHaveBeenCalledTimes(3);
    for (const [url, options] of fetchMock.mock.calls) {
      expect(url).toBe("/api/client-errors");
      expect(options).toMatchObject({ method: "POST", retry: 0 });
      expect(Object.keys(options.body).sort()).toEqual(["message", "path", "stack"]);
      expect(options.body.path).toBe(window.location.pathname);
    }
    expect(fetchMock.mock.calls.map((call) => call[1].body.message)).toEqual([
      "from vue",
      "from window",
      "from promise",
    ]);
  });

  it("falls back to the message of a window error event without an error object", async () => {
    install(true);

    listeners.error!({ error: null, message: "Script error." });
    await flush();

    expect(fetchMock.mock.calls[0]![1].body.message).toBe("Script error.");
  });

  it("drops duplicates and caps the reports of a page load", async () => {
    install(true);

    for (let i = 0; i < 50; i++) {
      listeners.unhandledrejection!({ reason: "same" });
    }
    for (let i = 0; i < 50; i++) {
      listeners.unhandledrejection!({ reason: `different ${i}` });
    }
    await flush();

    expect(fetchMock).toHaveBeenCalledTimes(5);
  });

  it("does not report the failure of a report", async () => {
    fetchMock.mockRejectedValue(new Error("offline"));
    install(true);

    listeners.error!({ error: new Error("first") });
    await flush();

    expect(fetchMock).toHaveBeenCalledTimes(1);
  });
});
