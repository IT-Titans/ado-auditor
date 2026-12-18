/**
 * Limits for an error report from the browser. The browser plugin cuts its report to these
 * sizes before it sends it, and the server cuts every field to them again before it writes
 * a log line, because it cannot trust what arrives.
 */
export const ERROR_REPORT_LIMITS = {
  /** Characters of the error message. */
  message: 500,
  /** Characters of the stack trace. */
  stack: 4000,
  /** Characters of the page path. */
  path: 200,
  /** Bytes of the whole request body. Room for the three fields above with JSON escaping. */
  body: 16 * 1024,
} as const;

/** What the browser sends to `POST /api/client-errors`, and nothing else. */
export interface ErrorReport {
  message: string;
  stack?: string;
  path?: string;
}
