import { describe, expect, it } from "vitest";
import { PassThrough, Readable } from "node:stream";
import { readLimitedBody } from "../read-limited-body";

function request(chunks: (string | Buffer)[], headers: Record<string, string> = {}) {
  return Object.assign(Readable.from(chunks, { objectMode: false }), { headers });
}

describe("readLimitedBody", () => {
  it("reads a body within the limit, also in several chunks", async () => {
    await expect(readLimitedBody(request(['{"a":', '"b"}']) as never, 100)).resolves.toBe('{"a":"b"}');
  });

  it("returns an empty text for an empty body", async () => {
    await expect(readLimitedBody(request([]) as never, 100)).resolves.toBe("");
  });

  it("accepts a body of exactly the limit", async () => {
    await expect(readLimitedBody(request(["12345"]) as never, 5)).resolves.toBe("12345");
  });

  it("does not read a body that Content-Length announces as too large", async () => {
    const req = request(["x".repeat(50)], { "content-length": "50" });

    await expect(readLimitedBody(req as never, 10)).resolves.toBeNull();
    expect(req.readableFlowing).toBe(true);
  });

  it("drops a body that turns out too large while it streams in", async () => {
    const req = request(["12345", "67890", "x"]);

    await expect(readLimitedBody(req as never, 10)).resolves.toBeNull();
  });

  it("returns null for a body that is not valid UTF-8", async () => {
    await expect(readLimitedBody(request([Buffer.from([0xff, 0xfe])]) as never, 10)).resolves.toBeNull();
  });

  it("returns null when the stream fails", async () => {
    const req = Object.assign(new PassThrough(), { headers: {} });
    const result = readLimitedBody(req as never, 10);

    req.destroy(new Error("reset"));

    await expect(result).resolves.toBeNull();
  });

  it("returns null when the connection closes before the end", async () => {
    const req = Object.assign(new PassThrough(), { headers: {} });
    const result = readLimitedBody(req as never, 10);

    req.destroy();

    await expect(result).resolves.toBeNull();
  });

  it("accepts a chunk that is a string", async () => {
    const req = Object.assign(new PassThrough({ encoding: "utf8" }), { headers: {} });
    const result = readLimitedBody(req as never, 10);

    req.end("abc");

    await expect(result).resolves.toBe("abc");
  });
});
