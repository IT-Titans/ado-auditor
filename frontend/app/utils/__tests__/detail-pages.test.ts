import { describe, expect, it } from "vitest";
import { usedIcons } from "~/constants/icons";
import {
  countRulesBySeverity,
  overallSummarySeverity,
  patBreadcrumbs,
  patCreatorLink,
  patPageTitle,
  userBreadcrumbs,
  userPageTitle,
} from "../detail-pages";

const summary = (totalCriticals: number, totalWarnings: number, totalOks: number) => ({
  totalCriticals,
  totalWarnings,
  totalOks,
});

describe("overallSummarySeverity", () => {
  it("is undefined without summaries", () => {
    expect(overallSummarySeverity([])).toBeUndefined();
    expect(overallSummarySeverity([undefined, undefined, undefined])).toBeUndefined();
  });

  it("is undefined when every count is 0", () => {
    expect(overallSummarySeverity([summary(0, 0, 0)])).toBeUndefined();
  });

  it("takes critical over warning over ok within one summary", () => {
    expect(overallSummarySeverity([summary(1, 1, 1)])).toBe("critical");
    expect(overallSummarySeverity([summary(0, 1, 1)])).toBe("warning");
    expect(overallSummarySeverity([summary(0, 0, 1)])).toBe("ok");
  });

  it("skips a missing or empty summary and uses the next one", () => {
    expect(overallSummarySeverity([undefined, summary(0, 0, 0), summary(0, 2, 0)])).toBe("warning");
  });

  it("lets the worst severity over all summaries win, not the first summary with a count", () => {
    expect(overallSummarySeverity([summary(0, 0, 3), summary(4, 0, 0)])).toBe("critical");
    expect(overallSummarySeverity([summary(0, 0, 3), summary(0, 1, 0)])).toBe("warning");
    expect(overallSummarySeverity([summary(0, 2, 0), summary(0, 0, 5), summary(1, 0, 0)])).toBe("critical");
  });

  it("keeps the result when the first summary already is the worst", () => {
    expect(overallSummarySeverity([summary(1, 0, 0), summary(0, 3, 3)])).toBe("critical");
    expect(overallSummarySeverity([summary(0, 1, 0), summary(0, 0, 3)])).toBe("warning");
    expect(overallSummarySeverity([summary(0, 0, 1), summary(0, 0, 3)])).toBe("ok");
  });
});

describe("countRulesBySeverity", () => {
  it("counts each severity", () => {
    const rules = [
      { severity: "critical" },
      { severity: "ok" },
      { severity: "warning" },
      { severity: "ok" },
      { severity: "critical" },
      { severity: "critical" },
    ] as const;
    expect(countRulesBySeverity(rules)).toEqual(summary(3, 1, 2));
  });

  it("returns zeros for no rules", () => {
    expect(countRulesBySeverity([])).toEqual(summary(0, 0, 0));
  });

  it("does not count a severity it does not know", () => {
    expect(countRulesBySeverity([{ severity: "info" as Severity }])).toEqual(summary(0, 0, 0));
  });
});

describe("page titles", () => {
  it("names the user and the PAT", () => {
    expect(userPageTitle({ userName: "Ada" })).toBe("User: Ada");
    expect(patPageTitle({ name: "deploy" })).toBe("PAT: deploy");
  });

  it("is empty while there is no data", () => {
    expect(userPageTitle(undefined)).toBe("");
    expect(patPageTitle(undefined)).toBe("");
  });
});

describe("userBreadcrumbs", () => {
  it("leads from the audit over the user list to the user", () => {
    expect(userBreadcrumbs("abc", { id: "u1", userName: "Ada" })).toEqual([
      { icon: usedIcons.home, to: "/audit/abc" },
      { label: "Users", icon: usedIcons.users.default, to: "/audit/abc/users" },
      { label: "User: Ada", to: "/audit/abc/users/u1" },
    ]);
  });

  it("reads User: undefined and links to # while there is no data", () => {
    expect(userBreadcrumbs("abc", undefined)[2]).toEqual({ label: "User: undefined", to: "/audit/abc/users/#" });
  });
});

describe("patBreadcrumbs", () => {
  it("leads from the audit over the PAT list to the PAT", () => {
    expect(patBreadcrumbs("abc", { id: "p1", name: "deploy" })).toEqual([
      { icon: usedIcons.home, to: "/audit/abc" },
      { label: "PATs", icon: usedIcons.pats.default, to: "/audit/abc/pats" },
      { label: "PAT: deploy", to: "/audit/abc/pats/p1" },
    ]);
  });

  it("reads PAT: undefined and links to the list while there is no data", () => {
    expect(patBreadcrumbs("abc", undefined)[2]).toEqual({ label: "PAT: undefined", to: "/audit/abc/pats/" });
  });
});

describe("patCreatorLink", () => {
  it("links to the user who created the PAT", () => {
    expect(patCreatorLink("abc", { userId: "u1" })).toBe("/audit/abc/users/u1");
  });
});
