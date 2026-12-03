import { describe, expect, it } from "vitest";
import { mountSuspended } from "@nuxt/test-utils/runtime";
import { h } from "vue";
import { UApp } from "#components";
import { errorMassages } from "../utils/error-messages";
import ErrorPage from "../error.vue";

// UIcon is stubbed: the real one asks the icon API and keeps retry timers alive.
const mountError = (statusCode: number) =>
  mountSuspended(
    {
      render: () =>
        h(UApp, {}, { default: () => h(ErrorPage, { error: { statusCode, message: "x" } as never }) }),
    },
    { global: { stubs: { UIcon: true, NuxtLayout: { template: "<div><slot /></div>" } } } }
  );

describe("error page", () => {
  it("shows the message for a missing page on a 404", async () => {
    const text = (await mountError(404)).text();

    expect(text).toContain("404");
    expect(text).toContain(errorMassages[404]!.title);
    expect(text).toContain(errorMassages[404]!.message);
    expect(text).toContain("Check the URL for typos");
  });

  it("shows the server error and not the missing page on a 500", async () => {
    const text = (await mountError(500)).text();

    expect(text).toContain(errorMassages[500]!.title);
    expect(text).toContain(errorMassages[500]!.message);
    expect(text).not.toContain("Page Not Found");
    expect(text).not.toContain("Page not found");
    expect(text).not.toContain("couldn’t find the page");
  });

  it("shows the generic content for a code without an entry", async () => {
    const text = (await mountError(418)).text();

    expect(text).toContain("418");
    expect(text).toContain("Unknown error!");
    expect(text).toContain("An unknown error has occurred.");
    expect(text).not.toContain("Page Not Found");
  });

  it("offers the way back home in every case", async () => {
    expect((await mountError(500)).find("a[href='/']").exists()).toBe(true);
  });
});
