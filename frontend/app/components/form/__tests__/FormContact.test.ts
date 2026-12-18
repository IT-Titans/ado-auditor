import { mockNuxtImport } from "@nuxt/test-utils/runtime";
import { beforeEach, describe, expect, it, vi } from "vitest";
import FormContact from "../FormContact.vue";
import { mountInApp } from "./mount-in-app";

const { fetchMock, toastAddMock } = vi.hoisted(() => ({ fetchMock: vi.fn(), toastAddMock: vi.fn() }));

// A real toast starts a 5 s timer inside the toast provider that outlives the test file.
mockNuxtImport("useToast", () => () => ({ add: toastAddMock }));
// $fetch is an import in application code, not a global, so it is mocked like one. Nuxt
// uses it while the application starts; until the first test it stays the real one.
mockNuxtImport("$fetch", (original) =>
  fetchMock.mockImplementation(original as typeof $fetch)
);

const mountForm = async () => {
  const wrapper = await mountInApp(FormContact);
  await vi.waitFor(() => expect(wrapper.find("form").exists()).toBe(true));
  return wrapper;
};

describe("FormContact after hydration", () => {
  beforeEach(() => {
    fetchMock.mockReset();
    toastAddMock.mockReset();
  });

  it("does not submit without a message and consent", async () => {
    const wrapper = await mountForm();
    await wrapper.find("form").trigger("submit");
    await vi.waitFor(() => expect(wrapper.text()).toContain("Please provide your message"));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("posts a valid message as json", async () => {
    fetchMock.mockResolvedValue({});
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Hello");
    const inputs = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await inputs[inputs.length - 1].setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [url, options] = fetchMock.mock.calls[0] ?? [];
    expect(url).toBe("/api/contact");
    expect(options.method).toBe("POST");
    // company is the hidden field the backend checks; it has to arrive, empty for a person.
    expect(JSON.parse(options.body)).toMatchObject({ message: "Hello", email: "a@b.de", acceptedDataPolicy: true, company: "" });
    await vi.waitFor(() => expect(toastAddMock).toHaveBeenCalledWith(expect.objectContaining({ title: "Success", color: "success" })));
  });

  it("does not submit a valid message without the data policy", async () => {
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Hello");
    const inputs = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await inputs[inputs.length - 1].setValue("a@b.de");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() =>
      expect(wrapper.text()).toContain("You have to accept the data policy to send a message.")
    );
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("does not submit an email address with a wrong format", async () => {
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Hello");
    const inputs = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await inputs[inputs.length - 1].setValue("not-an-address");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() => expect(wrapper.text()).toContain("Please enter a valid email address"));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("shows the error toast and no success toast when the request fails", async () => {
    fetchMock.mockRejectedValue(new Error("HTTP 500"));
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Hello");
    const inputs = wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");
    await inputs[inputs.length - 1].setValue("a@b.de");
    await wrapper.find('button[role="checkbox"]').trigger("click");
    await wrapper.find("form").trigger("submit");

    await vi.waitFor(() =>
      expect(toastAddMock).toHaveBeenCalledWith(expect.objectContaining({ title: "Error", color: "error" }))
    );
    expect(toastAddMock).toHaveBeenCalledTimes(1);
  });
});
