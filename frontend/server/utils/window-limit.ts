export interface WindowLimit {
  /** Takes one place in the current window. Returns `false` when the window is full. */
  tryTake(): boolean;
}

/**
 * A counter that allows `limit` calls per window of `windowMs` milliseconds and starts a new
 * window when the old one has run out. It lives in the memory of one process, so with two
 * instances each has its own count.
 *
 * @param limit - How many calls a window allows
 * @param windowMs - The length of a window in milliseconds
 * @param now - The clock, replaceable for a test
 */
export function createWindowLimit(
  limit: number,
  windowMs: number,
  now: () => number = Date.now
): WindowLimit {
  let windowStart = now();
  let taken = 0;

  return {
    tryTake() {
      const current = now();

      if (current - windowStart >= windowMs) {
        windowStart = current;
        taken = 0;
      }

      if (taken >= limit) {
        return false;
      }

      taken += 1;
      return true;
    },
  };
}
