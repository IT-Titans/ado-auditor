/**
 * Answers 200 as long as this server answers requests, for the probe of the hosting
 * platform.
 *
 * It calls nothing else, least of all the backend: a backend that is down is no reason to
 * restart the frontend. It is a server route, so it is answered before the page renderer
 * and its canonical host redirect (`app/middleware`), which a probe addressing the
 * container by IP or internal host name would otherwise run into.
 */
export default defineEventHandler((event) => {
  // A cached answer would report a healthy instance after it has stopped being one.
  setResponseHeader(event, "Cache-Control", "no-store");

  return { status: "healthy" };
});
