import { useMediaQuery, useMounted } from "@vueuse/core";
import { computed, type ComputedRef } from "vue";

/** Up to this width the audit area shows its sidebar as an overlay instead of a column. */
export const MOBILE_MEDIA_QUERY = "(max-width: 768px)";

/**
 * Whether the screen is narrow enough for the mobile layout.
 *
 * The server cannot know the width of the screen and renders the desktop layout. The first
 * render in the browser has to produce the same markup, otherwise Vue reports a hydration
 * mismatch and builds the affected part of the page a second time. `useMediaQuery` alone
 * answers from the real screen during that first render already. So its answer only counts
 * once the component is mounted; until then the result is `false`, as on the server.
 */
export function useIsMobile(): ComputedRef<boolean> {
  const matches = useMediaQuery(MOBILE_MEDIA_QUERY);
  const isMounted = useMounted();
  return computed(() => isMounted.value && matches.value);
}
