import { ERROR_REPORT_LIMITS, type ErrorReport } from "../../shared/utils/error-report";

/** How many different errors one page load reports. The rest is dropped. */
export const MAX_REPORTS_PER_PAGE_LOAD = 5;

/**
 * Takes from a thrown value what a report may carry: the message and the stack of an error,
 * and the path of the page. Nothing else of the value is read, so the `data` of a failed
 * request (which can hold a response body) and any property an error was given stay behind.
 * A thrown string counts as the message.
 *
 * @param value - Whatever was thrown or rejected
 * @param path - `location.pathname` of the page
 */
export function toErrorReport(value: unknown, path: string): ErrorReport {
  const { message, stack } = readErrorFields(value);

  return {
    message: message.slice(0, ERROR_REPORT_LIMITS.message),
    stack: stack?.slice(0, ERROR_REPORT_LIMITS.stack),
    path: path.slice(0, ERROR_REPORT_LIMITS.path),
  };
}

function readErrorFields(value: unknown): { message: string; stack?: string } {
  if (typeof value === "string") {
    return { message: value };
  }

  if (typeof value === "object" && value !== null) {
    const { message, stack } = value as { message?: unknown; stack?: unknown };

    return {
      message: typeof message === "string" && message !== "" ? message : "Unknown error",
      stack: typeof stack === "string" ? stack : undefined,
    };
  }

  return { message: "Unknown error" };
}

/**
 * Decides which errors of a page load are sent.
 *
 * An error that was reported before is dropped (same message and stack), and after
 * `MAX_REPORTS_PER_PAGE_LOAD` different ones nothing is sent any more, so a loop that
 * throws on every frame produces one report, not thousands. Sending is fire and forget: a
 * report that fails is dropped without a retry and without a report of the failure, which
 * would otherwise start a loop of its own.
 *
 * @param send - Sends one report to the server
 * @param getPath - Returns the path of the current page
 */
export function createErrorReporter(
  send: (report: ErrorReport) => unknown,
  getPath: () => string
): { report(value: unknown): void } {
  const seen = new Set<string>();

  return {
    report(value) {
      try {
        const report = toErrorReport(value, getPath());
        const key = `${report.message}\n${report.stack ?? ""}`;

        if (seen.has(key) || seen.size >= MAX_REPORTS_PER_PAGE_LOAD) {
          return;
        }
        seen.add(key);

        Promise.resolve()
          .then(() => send(report))
          .catch(() => {});
      } catch {
        // Reporting must never throw into the code that is already handling an error.
      }
    },
  };
}
