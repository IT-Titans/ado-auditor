import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { Readable } from "node:stream";

type Handler = (event: unknown) => Promise<unknown>;

const ID = "3f2b8c1e-9a4d-4e57-b6c0-1d2e3f4a5b6c";
const NO_CONTENT = Symbol("204");

const sendNoContent = vi.fn(() => NO_CONTENT);
let enabled: unknown;
let lines: Record<string, unknown>[];

function post(body: string | Buffer, headers: Record<string, string> = {}) {
  const req = Object.assign(Readable.from([body], { objectMode: false }), { headers });
  return { node: { req } };
}

function json(value: unknown) {
  return post(JSON.stringify(value));
}

async function load(): Promise<Handler> {
  vi.resetModules();
  return (await import("../client-errors.post")).default as Handler;
}

beforeEach(() => {
  enabled = true;
  lines = [];
  sendNoContent.mockClear();
  vi.stubGlobal("defineEventHandler", (fn: Handler) => fn);
  vi.stubGlobal("useRuntimeConfig", () => ({ sourceCommit: "", public: { errorReporting: enabled } }));
  vi.stubGlobal("sendNoContent", sendNoContent);
  vi.spyOn(process.stdout, "write").mockImplementation((chunk: string | Uint8Array) => {
    lines.push(JSON.parse(String(chunk)));
    return true;
  });
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("POST /api/client-errors", () => {
  it("writes a line with source browser and answers 204 without a body", async () => {
    const handler = await load();

    const answer = await handler(
      json({ message: "x is undefined", stack: "TypeError: x\n    at a", path: "/audit/abc" })
    );

    expect(answer).toBe(NO_CONTENT);
    expect(sendNoContent).toHaveBeenCalledTimes(1);
    expect(lines).toHaveLength(1);
    expect(lines[0]).toMatchObject({
      level: "error",
      source: "browser",
      message: "x is undefined",
      stack: "TypeError: x\n    at a",
      path: "/audit/abc",
    });
  });

  it("sanitises what the browser sends", async () => {
    const handler = await load();

    await handler(
      json({
        message: `[GET] "https://app.example/api/users?auditId=${ID}": 410`,
        stack: `at ${ID}`,
        path: `/audit/${ID}/users?x=1`,
      })
    );

    expect(JSON.stringify(lines)).not.toContain(ID);
    expect(lines[0]).toMatchObject({
      message: '[GET] "/api/users": 410',
      path: "/audit/{id}/users",
    });
  });

  it("cuts every field to its limit", async () => {
    const handler = await load();

    await handler(json({ message: "m".repeat(5000), stack: "s".repeat(5000), path: `/${"p".repeat(5000)}` }));

    expect((lines[0]!.message as string).length).toBe(500);
    expect((lines[0]!.stack as string).length).toBe(4000);
    expect((lines[0]!.path as string).length).toBe(200);
  });

  it("writes nothing and does not read the body while reporting is off", async () => {
    enabled = false;
    const handler = await load();
    const event = json({ message: "x" });

    await expect(handler(event)).resolves.toBe(NO_CONTENT);

    expect(lines).toEqual([]);
    expect(event.node.req.readableFlowing).toBeNull();
  });

  it("treats anything but the boolean true as off", async () => {
    enabled = "yes";
    const handler = await load();

    await handler(json({ message: "x" }));

    expect(lines).toEqual([]);
  });

  it.each([
    ["a body that is not JSON", post("{not json")],
    ["a JSON array", post("[1,2]")],
    ["JSON null", post("null")],
    ["a JSON string", post('"text"')],
    ["a report without a message", json({ stack: "s" })],
    ["a report with an empty message", json({ message: "" })],
    ["a message that is not text", json({ message: { a: 1 } })],
    ["an empty body", post("")],
  ])("answers 204 and writes nothing for %s", async (_name, event) => {
    const handler = await load();

    await expect(handler(event)).resolves.toBe(NO_CONTENT);
    expect(lines).toEqual([]);
  });

  it("drops a body over the limit, announced or streamed, and still answers 204", async () => {
    const handler = await load();
    const big = JSON.stringify({ message: "x", stack: "y".repeat(20_000) });

    await expect(handler(post(big, { "content-length": String(big.length) }))).resolves.toBe(NO_CONTENT);
    await expect(handler(post(big))).resolves.toBe(NO_CONTENT);

    expect(lines).toEqual([]);
  });

  it("ignores fields that are not text, and never writes unknown fields", async () => {
    const handler = await load();

    await handler(
      json({
        message: "x",
        stack: 5,
        path: { a: 1 },
        cookie: "sid=1",
        token: "secret-token",
        userAgent: "Mozilla",
      })
    );

    expect(lines).toHaveLength(1);
    expect(Object.keys(lines[0]!).sort()).toEqual(["commit", "level", "message", "source", "time"]);
    expect(JSON.stringify(lines)).not.toMatch(/secret-token|sid=1|Mozilla/);
  });

  it("writes at most 30 lines per minute in total and drops the rest silently", async () => {
    vi.useFakeTimers();
    try {
      const handler = await load();

      for (let i = 0; i < 40; i++) {
        await expect(handler(json({ message: `error ${i}` }))).resolves.toBe(NO_CONTENT);
      }
      expect(lines).toHaveLength(30);
      expect(lines.at(-1)!.message).toBe("error 29");

      vi.advanceTimersByTime(60_000);
      await handler(json({ message: "after the window" }));

      expect(lines).toHaveLength(31);
    } finally {
      vi.useRealTimers();
    }
  });

  it("lets garbage not use up the limit", async () => {
    const handler = await load();

    for (let i = 0; i < 100; i++) {
      await handler(post("garbage"));
    }
    await handler(json({ message: "real" }));

    expect(lines).toHaveLength(1);
  });
});
