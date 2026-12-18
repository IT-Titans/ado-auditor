import { describe, expect, it, vi } from "vitest";
import { createErrorReporter, MAX_REPORTS_PER_PAGE_LOAD, toErrorReport } from "../error-reporter";

const flush = () => new Promise((resolve) => setTimeout(resolve, 0));

describe("toErrorReport", () => {
  it("takes message, stack and path of an error", () => {
    const error = new Error("x is undefined");

    expect(toErrorReport(error, "/audit/abc")).toEqual({
      message: "x is undefined",
      stack: error.stack,
      path: "/audit/abc",
    });
  });

  it("reads nothing but message and stack of an error", () => {
    const error = Object.assign(new Error("failed"), {
      data: { token: "secret-token" },
      response: { _data: "body" },
      statusCode: 500,
    });

    expect(JSON.stringify(toErrorReport(error, "/"))).not.toMatch(/secret-token|body|500/);
  });

  it("uses a thrown string as the message", () => {
    expect(toErrorReport("plain", "/")).toEqual({ message: "plain", stack: undefined, path: "/" });
  });

  it("reads message and stack of an object that is not an Error", () => {
    expect(toErrorReport({ message: "m", stack: "s" }, "/")).toMatchObject({ message: "m", stack: "s" });
  });

  it.each([[undefined], [null], [42], [{}], [{ message: 5 }], [{ message: "" }]])(
    "reports %j as an unknown error",
    (value) => {
      expect(toErrorReport(value, "/").message).toBe("Unknown error");
    }
  );

  it("ignores a stack that is not text", () => {
    expect(toErrorReport({ message: "m", stack: 5 }, "/").stack).toBeUndefined();
  });

  it("cuts the fields to their limits", () => {
    const report = toErrorReport({ message: "m".repeat(9000), stack: "s".repeat(9000) }, "/" + "p".repeat(9000));

    expect(report.message).toHaveLength(500);
    expect(report.stack).toHaveLength(4000);
    expect(report.path).toHaveLength(200);
  });
});

describe("createErrorReporter", () => {
  it("sends a report with the path of the moment", async () => {
    const send = vi.fn();
    let path = "/audit/a";
    const reporter = createErrorReporter(send, () => path);

    reporter.report("first");
    path = "/audit/b";
    reporter.report("second");
    await flush();

    expect(send).toHaveBeenCalledTimes(2);
    expect(send.mock.calls[0]![0]).toMatchObject({ message: "first", path: "/audit/a" });
    expect(send.mock.calls[1]![0]).toMatchObject({ message: "second", path: "/audit/b" });
  });

  it("drops an error that was reported before", async () => {
    const send = vi.fn();
    const reporter = createErrorReporter(send, () => "/");

    for (let i = 0; i < 100; i++) {
      reporter.report({ message: "same", stack: "same stack" });
    }
    reporter.report({ message: "same", stack: "other stack" });
    await flush();

    expect(send).toHaveBeenCalledTimes(2);
  });

  it("sends at most the cap of different errors per page load", async () => {
    const send = vi.fn();
    const reporter = createErrorReporter(send, () => "/");

    for (let i = 0; i < MAX_REPORTS_PER_PAGE_LOAD + 20; i++) {
      reporter.report(`error ${i}`);
    }
    await flush();

    expect(send).toHaveBeenCalledTimes(MAX_REPORTS_PER_PAGE_LOAD);
  });

  it("drops a report whose sending is rejected, without a retry or a new report", async () => {
    const send = vi.fn(() => Promise.reject(new Error("offline")));
    const unhandled = vi.fn();
    process.on("unhandledRejection", unhandled);
    const reporter = createErrorReporter(send, () => "/");

    reporter.report("boom");
    await flush();
    reporter.report("boom");
    await flush();
    process.off("unhandledRejection", unhandled);

    expect(send).toHaveBeenCalledTimes(1);
    expect(unhandled).not.toHaveBeenCalled();
  });

  it("drops a report whose sending throws at once", async () => {
    const send = vi.fn(() => {
      throw new Error("sync");
    });
    const reporter = createErrorReporter(send, () => "/");

    expect(() => reporter.report("boom")).not.toThrow();
    await flush();

    expect(send).toHaveBeenCalledTimes(1);
  });

  it("never throws into the code that handles an error", () => {
    const reporter = createErrorReporter(vi.fn(), () => {
      throw new Error("no window");
    });

    expect(() => reporter.report("boom")).not.toThrow();
  });
});
