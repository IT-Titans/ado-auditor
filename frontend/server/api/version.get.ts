import { joinURL } from "ufo";
import type { H3Event } from "h3";

/** How long the backend may take to answer before this route reports it as missing. */
const BACKEND_TIMEOUT_MS = 3000;

interface BackendVersion {
  version: string;
  commit: string | null;
}

/**
 * Reports which version is deployed: the commit this frontend was built from, and what the
 * backend says about itself.
 *
 * Answers 200 when the backend cannot be reached, with `backend: null`, so it still shows
 * what the frontend runs while the backend is down. It does not use `getProxiedUrl`, which
 * throws when the backend address is missing.
 */
export default defineEventHandler(async (event) => {
  // The answer is only useful while it is current.
  setResponseHeader(event, "Cache-Control", "no-store");

  const { apiUrl, sourceCommit } = useRuntimeConfig();

  return {
    frontend: { commit: resolveSourceCommit(sourceCommit) },
    backend: await readBackendVersion(event, apiUrl),
  };
});

async function readBackendVersion(
  event: H3Event,
  apiUrl: string
): Promise<BackendVersion | null> {
  if (!apiUrl) {
    return null;
  }

  try {
    const answer = await $fetch<unknown>(joinURL(apiUrl, "/api/version"), {
      headers: getBackendHeaders(event),
      timeout: BACKEND_TIMEOUT_MS,
      // A probe of a broken backend should not wait for retries.
      retry: 0,
    });

    return toBackendVersion(answer);
  } catch (error) {
    console.warn(
      "The backend version is not available:",
      error instanceof Error ? error.message : error
    );
    return null;
  }
}

/**
 * Keeps the two fields this route promises and drops anything else, so an answer from a
 * wrong address does not end up in the response.
 */
function toBackendVersion(answer: unknown): BackendVersion | null {
  if (typeof answer !== "object" || answer === null) {
    return null;
  }

  const { version, commit } = answer as Record<string, unknown>;

  if (typeof version !== "string" || version === "") {
    return null;
  }

  return { version, commit: typeof commit === "string" ? commit : null };
}
