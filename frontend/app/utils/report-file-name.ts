/**
 * The names the report endpoint sends: ASCII letters, digits, space, dot, underscore and
 * hyphen, ending in `.pdf`. A header that holds anything else is not used as a file name.
 */
const SAFE_REPORT_FILE_NAME = /^[A-Za-z0-9 ._-]+\.pdf$/;

/**
 * Reads the file name of a download from its `Content-Disposition` header. Returns `null`
 * when the header is missing, cannot be read or names something other than a plain PDF file
 * name, so the caller falls back to a name of its own.
 */
export function fileNameFromContentDisposition(header: string | null | undefined): string | null {
  if (!header) {
    return null;
  }

  const name = extendedFileName(header) ?? plainFileName(header);

  return name !== null && SAFE_REPORT_FILE_NAME.test(name) ? name : null;
}

/** `filename*=UTF-8''Security%20Audit.pdf`, the form RFC 6266 prefers. */
function extendedFileName(header: string): string | null {
  const match = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(header);
  if (!match?.[1]) {
    return null;
  }

  try {
    return decodeURIComponent(match[1].trim());
  } catch {
    return null;
  }
}

/** `filename="Security Audit.pdf"` or `filename=report.pdf`. */
function plainFileName(header: string): string | null {
  const match = /filename\s*=\s*(?:"([^"]*)"|([^;]+))/i.exec(header);

  return (match?.[1] ?? match?.[2])?.trim() ?? null;
}

/**
 * The name used when the response names no file: the time of the download in UTC, in the
 * same form the report endpoint uses, without characters a file name must not hold.
 */
export function fallbackReportFileName(now: Date): string {
  const pad = (value: number) => String(value).padStart(2, "0");
  const date = `${now.getUTCFullYear()}-${pad(now.getUTCMonth() + 1)}-${pad(now.getUTCDate())}`;
  const time = `${pad(now.getUTCHours())}${pad(now.getUTCMinutes())}`;

  return `ado-audit-report_${date}_${time}.pdf`;
}
