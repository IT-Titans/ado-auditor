import { afterEach, describe, expect, it, vi } from "vitest";
import { mount } from "@vue/test-utils";
import { defineComponent, h, nextTick } from "vue";
import { MOBILE_MEDIA_QUERY, useIsMobile } from "../useIsMobile";

/** Replaces `window.matchMedia` with one that answers every query the same way. */
function stubMatchMedia(matches: boolean) {
  const matchMedia = vi.fn((query: string) => ({
    matches,
    media: query,
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
  }));
  vi.stubGlobal("matchMedia", matchMedia);
  return matchMedia;
}

/** Mounts a component that calls the composable and keeps what it answered during setup. */
function mountProbe() {
  let duringSetup: boolean | undefined;
  const Probe = defineComponent({
    setup() {
      const isMobile = useIsMobile();
      duringSetup = isMobile.value;
      return () => h("span", String(isMobile.value));
    },
  });
  const wrapper = mount(Probe);
  return { wrapper, duringSetup: () => duringSetup };
}

describe("useIsMobile", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("answers false during setup on a narrow screen, as the server does", () => {
    stubMatchMedia(true);
    const { duringSetup } = mountProbe();
    expect(duringSetup()).toBe(false);
  });

  it("answers true on a narrow screen once the component is mounted", async () => {
    const matchMedia = stubMatchMedia(true);
    const { wrapper } = mountProbe();
    await nextTick();
    expect(wrapper.text()).toBe("true");
    expect(matchMedia).toHaveBeenCalledWith(MOBILE_MEDIA_QUERY);
  });

  it("stays false on a wide screen after the component is mounted", async () => {
    stubMatchMedia(false);
    const { wrapper } = mountProbe();
    await nextTick();
    expect(wrapper.text()).toBe("false");
  });
});
