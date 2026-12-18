import { beforeEach, describe, expect, it, vi } from "vitest";
import { mockNuxtImport } from "@nuxt/test-utils/runtime";
import { getErrorMessage } from "~/utils/error-messages";
import FormStartAudit from "../FormStartAudit.vue";
import { mountInApp } from "./mount-in-app";

const { navigateToMock, fetchMock } = vi.hoisted(() => ({
  navigateToMock: vi.fn(),
  fetchMock: vi.fn(),
}));

mockNuxtImport("navigateTo", () => navigateToMock);
// $fetch is an import in application code, not a global, so it is mocked like one. Nuxt
// uses it while the application starts; until the first test it stays the real one.
mockNuxtImport("$fetch", (original) =>
  fetchMock.mockImplementation(original as typeof $fetch)
);

const mountForm = async () => {
  const wrapper = await mountInApp(FormStartAudit);
  await vi.waitFor(() => expect(wrapper.find("form").exists()).toBe(true));
  return wrapper;
};

describe("FormStartAudit after hydration", () => {
  beforeEach(() => {
    fetchMock.mockReset();
    navigateToMock.mockReset();
    vi.spyOn(console, "error").mockImplementation(() => {});
  });

  it("shows the form with a masked pat field", async () => {
    const wrapper = await mountForm();
    expect(wrapper.find('input[type="password"]').exists()).toBe(true);
    expect(wrapper.text()).toContain("Organization Name");
  });

  it("does not submit an empty form and names the missing fields", async () => {
    const wrapper = await mountForm();
    await wrapper.find("form").trigger("submit");
    await vi.waitFor(() =>
      expect(wrapper.text()).toContain("Personal Access Token is required.")
    );
    expect(wrapper.text()).toContain("Organization Name is required.");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("sends no request when every field is valid but the data policy is not accepted", async () => {
    fetchMock.mockResolvedValue({ data: { id: "abc" } });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    // The first checkbox is the data policy, the second the optional anonymous data
    // collection. Ticking only the second one must not be enough either.
    const [, anonymousLogging] = wrapper.findAll('button[role="checkbox"]');
    await anonymousLogging?.trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() =>
      expect(wrapper.text()).toContain("You have to accept the data policy to make an audit.")
    );
    expect(fetchMock).not.toHaveBeenCalled();
    expect(navigateToMock).not.toHaveBeenCalled();
  });

  it.each(["a/b", "a b", "-a", "a-", "contosä", "a".repeat(50)])(
    "does not submit the organization name %j and names the allowed characters",
    async (name) => {
      const wrapper = await mountForm();
      const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
      await org.setValue(name);
      await pat.setValue("secret-token");
      await email.setValue("a@b.de");
      await wrapper.find('button[role="checkbox"]').trigger("click");
      await wrapper.find("form").trigger("submit");

      await vi.waitFor(() => expect(wrapper.text()).toContain("letters A-Z, digits and hyphens"));
      expect(fetchMock).not.toHaveBeenCalled();
    }
  );

  it("posts the organization name contoso-dev unchanged", async () => {
    fetchMock.mockResolvedValue({ data: { id: "abc" } });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso-dev");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [, options] = fetchMock.mock.calls[0] ?? [];
    expect(JSON.parse(options.body)).toMatchObject({ organization: "contoso-dev" });
  });

  it("posts a name entered with spaces around it without them", async () => {
    fetchMock.mockResolvedValue({ data: { id: "abc" } });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("  contoso-dev ");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [, options] = fetchMock.mock.calls[0] ?? [];
    expect(JSON.parse(options.body)).toMatchObject({ organization: "contoso-dev" });
  });

  it("posts a valid form as json and opens the audit", async () => {
    fetchMock.mockResolvedValue({ data: { id: "abc" } });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [url, options] = fetchMock.mock.calls[0] ?? [];
    expect(url).toBe("/api/audit");
    expect(options.method).toBe("POST");
    expect(JSON.parse(options.body)).toMatchObject({
      organization: "contoso",
      pat: "secret-token",
      email: "a@b.de",
      acceptedDataPolicy: true,
      acceptedAnonymousAuditLogging: false,
    });
    await vi.waitFor(() => expect(navigateToMock).toHaveBeenCalledWith("/audit/abc"));
  });

  it("sends the consent to anonymous data collection when it is given", async () => {
    fetchMock.mockResolvedValue({ data: { id: "abc" } });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    for (const checkbox of wrapper.findAll('button[role="checkbox"]')) await checkbox.trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [, options] = fetchMock.mock.calls[0] ?? [];
    expect(JSON.parse(options.body)).toMatchObject({
      acceptedDataPolicy: true,
      acceptedAnonymousAuditLogging: true,
    });
  });

  it("shows the invalid credentials message for a 401", async () => {
    fetchMock.mockImplementation(async (_url, options) => {
      options.onResponseError({ response: { status: 401 } });
    });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("bad");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("Invalid Organization Name or PAT."));
  });

  it("says that Azure DevOps did not answer in time for a 504", async () => {
    fetchMock.mockImplementation(async (_url, options) => {
      options.onResponseError({ response: { status: 504 } });
    });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("Azure DevOps did not answer in time."));
  });

  it("says that Azure DevOps answered with incomplete data for a 502", async () => {
    fetchMock.mockImplementation(async (_url, options) => {
      options.onResponseError({
        response: {
          status: 502,
          _data: { statusCode: 502, data: "Azure DevOps answered with incomplete data: 'user.descriptor' is missing or invalid" },
        },
      });
    });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("Azure DevOps answered with incomplete data, so the audit could not be completed."));
    expect(wrapper.text()).not.toContain("user.descriptor");
  });

  it.each([
    [undefined],
    ["<html><body>Bad Gateway</body></html>"],
    [{ statusCode: 502, data: "<html><body>Bad Gateway</body></html>" }],
  ])("keeps the generic message for a 502 that does not come from the audit (%j)", async (body) => {
    fetchMock.mockImplementation(async (_url, options) => {
      options.onResponseError({ response: { status: 502, _data: body } });
    });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("An unknown error has occurred."));
    expect(wrapper.text()).not.toContain("Azure DevOps answered with incomplete data");
  });

  it.each([
    ["42", "Please try again in 42 seconds."],
    ["Fri, 18 Dec 2026 08:00:00 GMT", "Please try again in a minute."],
  ])("says that Azure DevOps is limiting the requests for a 503 with Retry-After %j", async (retryAfter, expected) => {
    fetchMock.mockImplementation(async (_url, options) => {
      options.onResponseError({ response: { status: 503, headers: new Headers({ "retry-after": retryAfter }) } });
    });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("Azure DevOps is limiting the requests"));
    expect(wrapper.text()).toContain(expected);
  });

  it("shows the message for a 500", async () => {
    fetchMock.mockImplementation(async (_url, options) => {
      options.onResponseError({ response: { status: 500, _data: {} } });
    });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain(getErrorMessage(500)));
  });

  it("keeps the generic message for a 503 without Retry-After", async () => {
    fetchMock.mockImplementation(async (_url, options) => {
      options.onResponseError({ response: { status: 503, headers: new Headers() } });
    });
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("An unknown error has occurred."));
    expect(wrapper.text()).not.toContain("Azure DevOps is limiting");
  });

  it("says that the service did not answer when the request fails without a response", async () => {
    fetchMock.mockRejectedValue(new TypeError("Failed to fetch"));
    const wrapper = await mountForm();
    const [org, pat, email] = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await org.setValue("contoso");
    await pat.setValue("secret-token");
    await email.setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("Something went wrong!"));
    expect(wrapper.text()).toContain("The service did not answer.");
    expect(navigateToMock).not.toHaveBeenCalled();
  });
});
