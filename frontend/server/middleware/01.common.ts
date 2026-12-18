import { sanitizePath } from "../utils/sanitize-log";

export default defineEventHandler((event) => {
  const start = performance.now();

  const { req, res } = event.node;
  res.on("finish", () => {
    const duration = Math.round(performance.now() - start);
    const statusCode = res.statusCode;
    const method = req.method;
    // The address as requested holds the audit id, which is the only key to an audit, and
    // for the page of a user the identifier of a person. The log gets the path with both
    // replaced and without the query string, the same form the error lines use.
    const url = sanitizePath(req.url ?? "") ?? "-";

    const timestamp = new Date().toLocaleString("en-US", {
      year: "numeric",
      month: "2-digit",
      day: "2-digit",
      hour: "2-digit",
      minute: "2-digit",
      second: "2-digit",
      hour12: false,
    });
    // Access Log
    console.log(
      `[${timestamp}] ${method} ${url} ${statusCode} - ${duration}ms`
    );
  });
});
