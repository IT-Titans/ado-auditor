import type { IncomingMessage } from "node:http";

type BodySource = Pick<IncomingMessage, "headers" | "on" | "resume">;

/**
 * Reads the body of a request as text, up to `limit` bytes. Returns `null` when the body is
 * larger, when it cannot be read to the end, or when it is not valid UTF-8 text.
 *
 * It never holds more than `limit` bytes. A body that is announced as too large through
 * `Content-Length` is not read at all. One that turns out too large while it streams in
 * (chunked, or with a wrong `Content-Length`) is dropped on the spot and the rest is read
 * and thrown away, so the caller can answer at once without closing the connection.
 *
 * @param request - The Node request
 * @param limit - The most bytes the body may have
 */
export function readLimitedBody(request: BodySource, limit: number): Promise<string | null> {
  const announced = Number(request.headers["content-length"]);

  if (Number.isFinite(announced) && announced > limit) {
    request.resume();
    return Promise.resolve(null);
  }

  return new Promise((resolve) => {
    const chunks: Buffer[] = [];
    let size = 0;
    let settled = false;

    const settle = (value: string | null) => {
      if (!settled) {
        settled = true;
        resolve(value);
      }
    };

    request.on("data", (chunk: Buffer | string) => {
      if (settled) {
        return;
      }

      const buffer = typeof chunk === "string" ? Buffer.from(chunk) : chunk;
      size += buffer.length;

      if (size > limit) {
        chunks.length = 0;
        settle(null);
        return;
      }

      chunks.push(buffer);
    });
    request.on("end", () => {
      try {
        settle(new TextDecoder("utf-8", { fatal: true }).decode(Buffer.concat(chunks)));
      } catch {
        settle(null);
      }
    });
    request.on("error", () => settle(null));
    request.on("close", () => settle(null));
  });
}
