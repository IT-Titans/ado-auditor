import { writeLog } from "./write-log";

/** What Nitro passes next to the error: the request, when there is one, and tags. */
export interface ServerErrorContext {
  event?: { path?: string };
  tags?: string[];
}

/**
 * The HTTP status an error carries, or `undefined` when it carries none.
 *
 * h3 errors have `statusCode`, errors of `$fetch` have `status` and `statusCode`.
 */
export function statusOf(error: unknown): number | undefined {
  if (typeof error !== "object" || error === null) {
    return undefined;
  }

  const { statusCode, status } = error as { statusCode?: unknown; status?: unknown };
  const value = typeof statusCode === "number" ? statusCode : status;

  return typeof value === "number" && Number.isFinite(value) ? value : undefined;
}

/**
 * Whether an error is an unhandled error of this server.
 *
 * An error with a status below 500 is the answer to a request that could not be served as
 * asked: 404 for an unknown address, 410 for an expired audit, 400, 401 or 429 passed on
 * from the backend. The caller gets that status and knows what to do; nobody operating the
 * server has to. An error with a status of 500 or above, or with none, is a failure of
 * this server or of the connection to the backend.
 */
export function isUnhandledServerError(error: unknown): boolean {
  const status = statusOf(error);

  return status === undefined || status >= 500;
}

/**
 * The handler of the Nitro hook `error`: writes a line for an unhandled error and ignores
 * the rest.
 */
export function logServerError(error: unknown, context: ServerErrorContext = {}): void {
  if (!isUnhandledServerError(error)) {
    return;
  }

  const isError = error instanceof Error;

  writeLog({
    level: "error",
    source: "nuxt-server",
    message: isError ? error.message : String(error),
    stack: isError ? error.stack : undefined,
    path: context.event?.path,
    status: statusOf(error),
  });
}
