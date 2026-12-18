import { logServerError } from "../utils/server-error";

/**
 * Writes a log line for every unhandled error of the Nuxt server. What counts as unhandled
 * is decided in `isUnhandledServerError`.
 *
 * The hook `error` of Nitro is called for an error in a request handler, in the renderer
 * and for what code reports with `captureError`.
 */
export default defineNitroPlugin((nitroApp) => {
  nitroApp.hooks.hook("error", (error, context) => {
    logServerError(error, context);
  });
});
