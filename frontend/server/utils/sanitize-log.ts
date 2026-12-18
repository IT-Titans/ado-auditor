import { ERROR_REPORT_LIMITS } from "../../shared/utils/error-report";

/** The replacement for everything that identifies an audit or a person in an audit. */
const PLACEHOLDER = "{id}";

/**
 * A GUID in the written form (with dashes) or as 32 hexadecimal digits, which ASP.NET
 * accepts for a `Guid` as well. Neighbouring hexadecimal digits are excluded so a longer
 * hash is not cut into pieces.
 */
const GUID =
  /(?<![0-9a-f])(?:[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9a-f]{32})(?![0-9a-f])/gi;

/** `scheme://authority`, up to the first character that cannot belong to an address. */
const ABSOLUTE_URL = /\b[a-z][a-z0-9+.-]*:\/\/[^\s"'<>`)\]}]*/gi;

/** A path that is followed by a query string or a fragment, and that part. */
const PATH_WITH_QUERY = /(\/[^\s"'<>`?#)]*)[?#][^\s"'<>`)]*/g;

/**
 * The segment after `users` or `pats` in a path. The page of a user is
 * `/audit/{id}/users/{descriptor}`, and the descriptor of Azure DevOps names a person in
 * the audited organisation.
 */
const PERSON_SEGMENT = /\/(users|pats)\/[^/\s"'<>`?#)]+/gi;

/** Marks that a field was cut. */
const ELLIPSIS = "…";

function toPath(url: string): string {
  const withoutAuthority = url.replace(/^[a-z][a-z0-9+.-]*:\/\/[^/?#]*/i, "");
  const end = withoutAuthority.search(/[?#]/);
  const path = end === -1 ? withoutAuthority : withoutAuthority.slice(0, end);

  return path === "" ? "/" : path;
}

function cut(value: string, maxLength: number): string {
  return value.length <= maxLength
    ? value
    : value.slice(0, Math.max(0, maxLength - ELLIPSIS.length)) + ELLIPSIS;
}

function mask(value: string): string {
  return value
    .replace(ABSOLUTE_URL, toPath)
    .replace(PATH_WITH_QUERY, "$1")
    .replace(GUID, PLACEHOLDER)
    .replace(PERSON_SEGMENT, `/$1/${PLACEHOLDER}`);
}

/**
 * Makes free text safe to write into a log line: absolute URLs shrink to their path, the
 * query string and fragment of a path are dropped, every GUID and the identifier of a user
 * in a path become `{id}`. The text is cut to `maxLength` characters afterwards, so a
 * GUID cannot be cut in half and escape the replacement.
 *
 * Line breaks and control characters stay in the text. They cannot break the format
 * because the line is written as JSON, which encodes them.
 *
 * @param value - The text, for example an error message or a stack trace
 * @param maxLength - The most characters the result may have
 */
export function sanitizeText(value: string, maxLength: number): string {
  return cut(mask(value), maxLength);
}

/**
 * Reduces a request address to a path that is safe to log. Returns `undefined` when the
 * input is not a path, so an arbitrary string from a browser never becomes the `path`.
 *
 * @param value - A path, with or without query string, or an absolute URL
 */
export function sanitizePath(value: string): string | undefined {
  const trimmed = value.trim();
  const path = trimmed === "" ? "" : mask(toPath(trimmed));

  return path.startsWith("/") ? cut(path, ERROR_REPORT_LIMITS.path) : undefined;
}
