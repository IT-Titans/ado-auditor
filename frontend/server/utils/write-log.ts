import { ERROR_REPORT_LIMITS } from "../../shared/utils/error-report";
import { sanitizePath, sanitizeText } from "./sanitize-log";
import { resolveSourceCommit } from "./source-commit";

export type LogLevel = "error" | "warn";
export type LogSource = "nuxt-server" | "browser";

export interface LogEvent {
  level: LogLevel;
  source: LogSource;
  message: string;
  stack?: string;
  /** A request path. Query string and fragment are dropped, GUIDs are replaced. */
  path?: string;
  /** The HTTP status that went with the error, when there was one. */
  status?: number;
}

/**
 * Writes one event as one line of JSON to standard output, which is where the hosting
 * platform collects the output of the container.
 *
 * The line has these fields and no others: `time`, `level`, `source`, `message`, `stack`,
 * `path`, `status` and `commit`. `stack`, `path` and `status` are left out when there is
 * nothing to say. Every text goes through the sanitiser first. Nothing of the request is
 * ever passed in: no body, header, cookie, address or user agent, so none can be logged.
 *
 * Never throws: it runs inside error handling, where a second failure would hide the first.
 */
export function writeLog(event: LogEvent): void {
  try {
    const stack = event.stack
      ? sanitizeText(event.stack, ERROR_REPORT_LIMITS.stack)
      : undefined;
    const path = event.path ? sanitizePath(event.path) : undefined;

    const line = {
      time: new Date().toISOString(),
      level: event.level,
      source: event.source,
      message: sanitizeText(event.message, ERROR_REPORT_LIMITS.message),
      stack: stack || undefined,
      path,
      status: isStatus(event.status) ? event.status : undefined,
      commit: resolveSourceCommit(useRuntimeConfig().sourceCommit),
    };

    // JSON.stringify drops the keys that are undefined. U+2028 and U+2029 stay as they are
    // in its output, and some collectors split lines on them, so they are escaped here.
    const text = JSON.stringify(line)
      .replace(/\u2028/g, "\\u2028")
      .replace(/\u2029/g, "\\u2029");

    process.stdout.write(`${text}\n`);
  } catch {
    // Nothing sensible is left to do when writing the log fails.
  }
}

function isStatus(value: unknown): value is number {
  return Number.isInteger(value) && (value as number) >= 100 && (value as number) <= 599;
}
