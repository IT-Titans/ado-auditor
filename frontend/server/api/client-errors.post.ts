import { ERROR_REPORT_LIMITS } from "../../shared/utils/error-report";
import { readLimitedBody } from "../utils/read-limited-body";
import { createWindowLimit } from "../utils/window-limit";
import { writeLog } from "../utils/write-log";

/** How many reports of browsers this instance writes per minute, all visitors together. */
const REPORTS_PER_MINUTE = 30;

const limit = createWindowLimit(REPORTS_PER_MINUTE, 60_000);

/**
 * Takes an error report from the browser and writes it as a log line.
 *
 * It does not forward anything to the backend. It answers 204 to everything: to a report
 * that was written, to one that was dropped because it is malformed, too large or over the
 * limit, and to any request while reporting is switched off. The answer says nothing about
 * what was done with the input and never contains any of it.
 *
 * Reporting is switched on with `NUXT_PUBLIC_ERROR_REPORTING=true`. While it is off the
 * route does not even read the body.
 */
export default defineEventHandler(async (event) => {
  const { errorReporting } = useRuntimeConfig(event).public;

  if (errorReporting === true) {
    const report = parseReport(await readLimitedBody(event.node.req, ERROR_REPORT_LIMITS.body));

    // Taking a place only for a valid report keeps garbage from using up the limit.
    if (report && limit.tryTake()) {
      writeLog({ level: "error", source: "browser", ...report });
    }
  }

  return sendNoContent(event);
});

function parseReport(
  body: string | null
): { message: string; stack?: string; path?: string } | undefined {
  if (body === null) {
    return undefined;
  }

  let parsed: unknown;
  try {
    parsed = JSON.parse(body);
  } catch {
    return undefined;
  }

  if (typeof parsed !== "object" || parsed === null || Array.isArray(parsed)) {
    return undefined;
  }

  const { message, stack, path } = parsed as Record<string, unknown>;

  if (typeof message !== "string" || message === "") {
    return undefined;
  }

  return {
    message,
    stack: typeof stack === "string" ? stack : undefined,
    path: typeof path === "string" ? path : undefined,
  };
}
