/**
 * Sends the errors of the browser to `POST /api/client-errors`, which writes them to the log
 * of the server.
 *
 * Off unless `NUXT_PUBLIC_ERROR_REPORTING` is `true`: then it registers nothing. It sends
 * the message and the stack of the error and `location.pathname`, never the state of a form,
 * the token or the body of a response.
 */
export default defineNuxtPlugin((nuxtApp) => {
  const { errorReporting } = useRuntimeConfig().public;

  if (errorReporting !== true) {
    return;
  }

  const reporter = createErrorReporter(
    (report) =>
      $fetch("/api/client-errors", { method: "POST", body: report, retry: 0 }),
    () => window.location.pathname
  );

  nuxtApp.hook("vue:error", (error) => reporter.report(error));
  window.addEventListener("error", (event) =>
    reporter.report(event.error ?? event.message)
  );
  window.addEventListener("unhandledrejection", (event) =>
    reporter.report(event.reason)
  );
});
