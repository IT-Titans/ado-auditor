import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { mockNuxtImport, mountSuspended } from "@nuxt/test-utils/runtime";
import { ref } from "vue";
import ExportButton from "../ExportButton.vue";

const { useAsyncDataMock, fetchMock } = vi.hoisted(() => ({
  useAsyncDataMock: vi.fn(),
  fetchMock: vi.fn(),
}));

// Nuxt calls useAsyncData itself while the application starts, which happens after this
// mock is registered. It hands over to the real one until a test replaces it.
mockNuxtImport("useAsyncData", (original) =>
  useAsyncDataMock.mockImplementation(original as typeof useAsyncData)
);
// $fetch is an import in application code, not a global, so it is mocked like one.
mockNuxtImport("$fetch", (original) =>
  fetchMock.mockImplementation(original as typeof $fetch)
);

const clickExport = async () => {
  const wrapper = await mountSuspended(ExportButton);
  const vm = wrapper.vm as unknown as { handleClick: () => Promise<void> };
  return vm.handleClick();
};

/** Lets the component run its own request against a response with the given header. */
const answerWith = (blob: Blob, contentDisposition: string | null) => {
  fetchMock.mockImplementation(async (_url, options) => {
    const headers = new Headers();
    if (contentDisposition !== null) {
      headers.set("content-disposition", contentDisposition);
    }
    options.onResponse({ response: { headers } });
    return blob;
  });
  useAsyncDataMock.mockImplementation(async (handler: () => Promise<Blob>) => ({
    data: ref(await handler()),
    error: ref(null),
  }));
};

describe("ExportButton", () => {
  const createObjectURL = vi.fn(() => "blob:report");
  const downloads: string[] = [];

  beforeEach(() => {
    useAsyncDataMock.mockReset();
    fetchMock.mockReset();
    createObjectURL.mockClear();
    downloads.length = 0;
    vi.stubGlobal("URL", Object.assign(URL, { createObjectURL, revokeObjectURL: vi.fn() }));
    vi.spyOn(console, "error").mockImplementation(() => {});
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(function (this: HTMLAnchorElement) {
      downloads.push(this.download);
    });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("offers the downloaded report as a blob url", async () => {
    const blob = new Blob(["pdf"]);
    useAsyncDataMock.mockResolvedValue({ data: ref(blob), error: ref(null) });

    await clickExport();

    expect(createObjectURL).toHaveBeenCalledWith(blob);
  });

  it("names the download as the report endpoint does", async () => {
    answerWith(
      new Blob(["pdf"]),
      "attachment; filename=\"Security Audit Contoso 2026-03-14_0930.pdf\"; filename*=UTF-8''Security%20Audit%20Contoso%202026-03-14_0930.pdf"
    );

    await clickExport();

    expect(downloads).toEqual(["Security Audit Contoso 2026-03-14_0930.pdf"]);
  });

  it.each([
    ["no file name", null],
    ["a file name that is not a plain pdf name", "attachment; filename=\"../report 09:30.pdf\""],
  ])("names the download after the current time in UTC when the answer has %s", async (_case, header) => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2026-03-04T05:06:07+02:00"));
    answerWith(new Blob(["pdf"]), header);

    await clickExport();

    expect(downloads).toEqual(["ado-audit-report_2026-03-04_0306.pdf"]);
  });

  it("does not build a download link when the report is empty", async () => {
    useAsyncDataMock.mockResolvedValue({ data: ref(null), error: ref(null) });

    await expect(clickExport()).rejects.toBeDefined();

    expect(createObjectURL).not.toHaveBeenCalled();
  });

  it("does not build a download link when the request failed", async () => {
    useAsyncDataMock.mockResolvedValue({ data: ref(null), error: ref(new Error("boom")) });

    await expect(clickExport()).rejects.toBeDefined();

    expect(createObjectURL).not.toHaveBeenCalled();
  });
});
