import { describe, expect, it } from "vitest";
import { fallbackReportFileName, fileNameFromContentDisposition } from "../report-file-name";

describe("fileNameFromContentDisposition", () => {
  it("reads the header ASP.NET Core sends for the report", () => {
    const header =
      "attachment; filename=\"Security Audit Contoso 2026-03-14_0930.pdf\"; filename*=UTF-8''Security%20Audit%20Contoso%202026-03-14_0930.pdf";

    expect(fileNameFromContentDisposition(header)).toBe("Security Audit Contoso 2026-03-14_0930.pdf");
  });

  it("prefers the extended form over the plain one", () => {
    const header = "attachment; filename=\"plain.pdf\"; filename*=UTF-8''extended.pdf";

    expect(fileNameFromContentDisposition(header)).toBe("extended.pdf");
  });

  it.each([
    ["attachment; filename=\"report.pdf\"", "report.pdf"],
    ["attachment; filename=report.pdf", "report.pdf"],
    ["attachment; FILENAME = report.pdf ; size=3", "report.pdf"],
  ])("reads the plain form %j", (header, expected) => {
    expect(fileNameFromContentDisposition(header)).toBe(expected);
  });

  it.each([null, undefined, "", "attachment", "inline; name=report.pdf"])(
    "returns null when the header %j names no file",
    (header) => {
      expect(fileNameFromContentDisposition(header)).toBeNull();
    }
  );

  it.each([
    ["a path", "attachment; filename=\"../../report.pdf\""],
    ["a colon", "attachment; filename=\"report 09:30.pdf\""],
    ["another extension", "attachment; filename=\"report.exe\""],
    ["an encoded slash", "attachment; filename*=UTF-8''a%2Fb.pdf"],
    ["a non-ASCII letter", "attachment; filename*=UTF-8''B%C3%BCro.pdf"],
    ["an empty name", "attachment; filename=\"\""],
  ])("does not use a name with %s", (_case, header) => {
    expect(fileNameFromContentDisposition(header)).toBeNull();
  });

  it("falls back to the plain form when the extended one cannot be decoded", () => {
    const header = "attachment; filename=\"report.pdf\"; filename*=UTF-8''%E0%A4%A";

    expect(fileNameFromContentDisposition(header)).toBe("report.pdf");
  });
});

describe("fallbackReportFileName", () => {
  it("names the report after the time in UTC, without a colon", () => {
    const name = fallbackReportFileName(new Date("2026-03-04T05:06:07+02:00"));

    expect(name).toBe("ado-audit-report_2026-03-04_0306.pdf");
    expect(name).toMatch(/^[A-Za-z0-9 ._-]+\.pdf$/);
  });
});
