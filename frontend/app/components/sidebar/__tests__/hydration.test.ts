import { afterEach, describe, expect, it, vi } from "vitest";
import { createSSRApp, h, nextTick } from "vue";
import { renderToString } from "vue/server-renderer";
import { Sidebar, SidebarProvider } from "#components";

// The server renders the desktop sidebar for every visitor, because it does not know the
// width of the screen. On a phone the browser used to render the overlay instead during
// hydration; Vue then reported a mismatch and built the sidebar a second time.
describe("sidebar hydration on a narrow screen", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
    document.body.innerHTML = "";
  });

  const createApp = () =>
    createSSRApp({
      render: () =>
        h(SidebarProvider, {}, { default: () => h(Sidebar, { collapsible: "icon" }, { default: () => h("nav", "Menu") }) }),
    });

  const stubMatchMedia = (matches: boolean) =>
    vi.stubGlobal(
      "matchMedia",
      vi.fn((query: string) => ({ matches, media: query, addEventListener: vi.fn(), removeEventListener: vi.fn() }))
    );

  it("hydrates the server markup without a mismatch and then switches to the overlay", async () => {
    stubMatchMedia(false);
    const serverHtml = await renderToString(createApp());
    expect(serverHtml).toContain('data-slot="sidebar"');

    const container = document.createElement("div");
    container.innerHTML = serverHtml;
    document.body.appendChild(container);

    stubMatchMedia(true);
    const warn = vi.spyOn(console, "warn").mockImplementation(() => {});
    const error = vi.spyOn(console, "error").mockImplementation(() => {});
    const app = createApp();
    app.mount(container);

    const hydrationMessages = [...warn.mock.calls, ...error.mock.calls]
      .map((call) => String(call[0]))
      .filter((message) => /hydration/i.test(message));
    expect(hydrationMessages).toEqual([]);

    // After mounting, the phone gets the overlay: the desktop sidebar leaves the page.
    await nextTick();
    await nextTick();
    expect(container.querySelector('[data-slot="sidebar"][data-state]')).toBeNull();

    app.unmount();
  });
});
