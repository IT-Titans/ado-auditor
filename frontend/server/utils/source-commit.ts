const COMMIT_HASH = /^[0-9a-f]{7,64}$/i;

/**
 * The commit this image was built from, as it is reported by `/api/version`.
 *
 * Accepts a full or abbreviated hexadecimal commit hash and nothing else. An empty value,
 * which is what a build without the build argument leaves behind, and a value the pipeline
 * failed to substitute both come back as `null`, so a consumer never has to tell an empty
 * string from a missing commit.
 *
 * @param value - The value of the runtime configuration key `sourceCommit`
 */
export function resolveSourceCommit(value: unknown): string | null {
  if (typeof value !== "string") {
    return null;
  }

  const trimmed = value.trim();

  return COMMIT_HASH.test(trimmed) ? trimmed.toLowerCase() : null;
}
