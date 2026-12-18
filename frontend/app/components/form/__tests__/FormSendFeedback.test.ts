import { mockNuxtImport } from "@nuxt/test-utils/runtime";
import { beforeEach, describe, expect, it, vi } from "vitest";
import FormSendFeedback from "../FormSendFeedback.vue";
import { mountInApp } from "./mount-in-app";

const { fetchMock, toastAddMock, closeMock, errorHandlerMock } = vi.hoisted(() => ({
  errorHandlerMock: vi.fn(),
  fetchMock: vi.fn(),
  toastAddMock: vi.fn(),
  closeMock: vi.fn(),
}));

// A real toast starts a 5 s timer inside the toast provider that outlives the test file.
mockNuxtImport("useToast", () => () => ({ add: toastAddMock }));
// $fetch is an import in application code, not a global, so it is mocked like one. Nuxt
// uses it while the application starts; until the first test it stays the real one.
mockNuxtImport("$fetch", (original) =>
  fetchMock.mockImplementation(original as typeof $fetch)
);

const mountForm = async () => {
  const wrapper = await mountInApp(FormSendFeedback, { auditId: "audit-1", onClose: closeMock }, errorHandlerMock);
  await vi.waitFor(() => expect(wrapper.find("form").exists()).toBe(true));
  return wrapper;
};

type Wrapper = Awaited<ReturnType<typeof mountForm>>;

const submit = (wrapper: Wrapper) => wrapper.find("form").trigger("submit");
const acceptDataPolicy = (wrapper: Wrapper) => wrapper.find('button[role="checkbox"]').trigger("click");
const textInputs = (wrapper: Wrapper) => wrapper.findAll("input:not([type=checkbox]):not([data-hidden])");

/**
 * Answers like ofetch: a hook runs for every response (onResponse) or for a 4xx or 5xx
 * (onResponseError), and $fetch rejects for an error status.
 */
const answerWith = (status: number) =>
  fetchMock.mockImplementation(async (_url, options) => {
    const context = { response: { status, statusText: "" } };
    await options.onResponse?.(context);
    if (status >= 400) {
      await options.onResponseError?.(context);
      throw new Error(`HTTP ${status}`);
    }
    return {};
  });

describe("FormSendFeedback after hydration", () => {
  beforeEach(() => {
    fetchMock.mockReset();
    toastAddMock.mockReset();
    closeMock.mockReset();
    errorHandlerMock.mockReset();
    vi.spyOn(console, "error").mockImplementation(() => {});
  });

  it("does not submit an empty form and names the missing feedback and the consent", async () => {
    const wrapper = await mountForm();
    await submit(wrapper);
    await vi.waitFor(() => expect(wrapper.text()).toContain("Please enter your feedback"));
    expect(wrapper.text()).toContain("You must accept the data policy.");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("does not submit feedback without the data policy", async () => {
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Add a dark mode");
    await submit(wrapper);
    await vi.waitFor(() => expect(wrapper.text()).toContain("You must accept the data policy."));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("does not submit the data policy without feedback", async () => {
    const wrapper = await mountForm();
    await acceptDataPolicy(wrapper);
    await submit(wrapper);
    await vi.waitFor(() => expect(wrapper.text()).toContain("Please enter your feedback"));
    expect(wrapper.text()).not.toContain("You must accept the data policy.");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("does not submit an email address with a wrong format", async () => {
    const wrapper = await mountForm();
    const [, email] = textInputs(wrapper);
    await wrapper.find("textarea").setValue("Add a dark mode");
    await email?.setValue("not-an-address");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);
    await vi.waitFor(() => expect(wrapper.text()).toContain("Please enter a valid email address"));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each(["", "   "])("sends an email field that was filled and then cleared to %j as null", async (rest) => {
    answerWith(200);
    const wrapper = await mountForm();
    const [name, email] = textInputs(wrapper);
    await wrapper.find("textarea").setValue("Add a dark mode");
    await name?.setValue("Ada");
    await name?.setValue(rest);
    await email?.setValue("ada@example.com");
    await email?.setValue(rest);
    await acceptDataPolicy(wrapper);
    await submit(wrapper);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [, options] = fetchMock.mock.calls[0] ?? [];
    expect(options.body).toEqual({
      acceptedDataPolicy: true,
      name: null,
      email: null,
      feedback: "Add a dark mode",
    });
    expect(wrapper.text()).not.toContain("Please enter a valid email address");
  });

  it("does not submit an email address longer than 300 characters", async () => {
    const wrapper = await mountForm();
    const [, email] = textInputs(wrapper);
    await wrapper.find("textarea").setValue("Add a dark mode");
    await email?.setValue("a".repeat(300) + "@b.de");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);
    await vi.waitFor(() => expect(wrapper.text()).toContain("Your email has a wrong format."));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("does not submit a name longer than 200 characters", async () => {
    const wrapper = await mountForm();
    const [name] = textInputs(wrapper);
    await wrapper.find("textarea").setValue("Add a dark mode");
    await name?.setValue("n".repeat(201));
    await acceptDataPolicy(wrapper);
    await submit(wrapper);
    await vi.waitFor(() => expect(wrapper.text()).toContain("The name can have max 200 characters"));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("does not submit feedback longer than 3000 characters", async () => {
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("f".repeat(3001));
    await acceptDataPolicy(wrapper);
    await submit(wrapper);
    await vi.waitFor(() => expect(wrapper.text()).toContain("Feedback can have max 3000 characters"));
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("sends feedback without name and email as null, with the audit id in the query", async () => {
    answerWith(200);
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Add a dark mode");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [url, options] = fetchMock.mock.calls[0] ?? [];
    expect(url).toBe("/api/feedback");
    expect(options.method).toBe("POST");
    expect(options.query).toEqual({ auditId: "audit-1" });
    expect(options.body).toEqual({
      acceptedDataPolicy: true,
      name: null,
      email: null,
      feedback: "Add a dark mode",
    });
  });

  it("sends name and email when they are given", async () => {
    answerWith(200);
    const wrapper = await mountForm();
    const [name, email] = textInputs(wrapper);
    await name?.setValue("Ada");
    await email?.setValue("ada@example.com");
    await wrapper.find("textarea").setValue("Add a dark mode");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);

    await vi.waitFor(() => expect(fetchMock).toHaveBeenCalledTimes(1));
    const [, options] = fetchMock.mock.calls[0] ?? [];
    expect(options.body).toEqual({
      acceptedDataPolicy: true,
      name: "Ada",
      email: "ada@example.com",
      feedback: "Add a dark mode",
    });
  });

  it("thanks the user and closes the form after a successful send", async () => {
    answerWith(200);
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Add a dark mode");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);

    await vi.waitFor(() => expect(closeMock).toHaveBeenCalledTimes(1));
    expect(toastAddMock).toHaveBeenCalledTimes(1);
    expect(toastAddMock).toHaveBeenCalledWith(
      expect.objectContaining({ title: "Successfully submit idea", color: "info" })
    );
  });

  it("shows only the error toast and keeps the form open and filled when the backend answers with an error status", async () => {
    answerWith(500);
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Add a dark mode");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);

    await vi.waitFor(() => expect(toastAddMock).toHaveBeenCalled());
    expect(toastAddMock).toHaveBeenCalledTimes(1);
    expect(toastAddMock).toHaveBeenCalledWith({
      title: "Error",
      description: "There was an error sending your idea. Please try again.",
      color: "error",
    });
    expect(closeMock).not.toHaveBeenCalled();
    expect((wrapper.find("textarea").element as HTMLTextAreaElement).value).toBe("Add a dark mode");
    expect(errorHandlerMock).not.toHaveBeenCalled();
  });

  it("shows the error toast and keeps the form open when the request fails without an answer", async () => {
    fetchMock.mockRejectedValue(new Error("network down"));
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Add a dark mode");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);

    await vi.waitFor(() => expect(toastAddMock).toHaveBeenCalled());
    expect(toastAddMock).toHaveBeenCalledTimes(1);
    expect(toastAddMock).toHaveBeenCalledWith(expect.objectContaining({ title: "Error", color: "error" }));
    expect(closeMock).not.toHaveBeenCalled();
    expect((wrapper.find("textarea").element as HTMLTextAreaElement).value).toBe("Add a dark mode");
    // Only the message is logged: the error of $fetch carries the request with the text of the form.
    expect(console.error).toHaveBeenCalledWith("Error sending idea:", "network down");
    // The rejection is handled, so Vue has nothing to hand to the error handler.
    expect(errorHandlerMock).not.toHaveBeenCalled();
  });

  it("can be sent again after a failed send", async () => {
    fetchMock.mockRejectedValueOnce(new Error("network down")).mockResolvedValue({});
    const wrapper = await mountForm();
    await wrapper.find("textarea").setValue("Add a dark mode");
    await acceptDataPolicy(wrapper);
    await submit(wrapper);
    await vi.waitFor(() => expect(toastAddMock).toHaveBeenCalledTimes(1));
    await submit(wrapper);

    await vi.waitFor(() => expect(closeMock).toHaveBeenCalledTimes(1));
    expect(fetchMock).toHaveBeenCalledTimes(2);
    expect(toastAddMock.mock.calls.map(([toast]) => toast.title)).toEqual(["Error", "Successfully submit idea"]);
  });

  it("closes the form on Cancel without sending anything", async () => {
    const wrapper = await mountForm();
    const cancel = wrapper.findAll("button").find((button: { text: () => string }) => button.text() === "Cancel");
    await cancel?.trigger("click");
    expect(closeMock).toHaveBeenCalledTimes(1);
    expect(fetchMock).not.toHaveBeenCalled();
  });
});
