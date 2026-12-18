import { describe, expect, it } from "vitest";
import {
  buildRings,
  buildStats,
  cardDisplay,
  cardLinkTitle,
  cardLinksDisabled,
  cardOverviewLink,
  cardStatusText,
  countsOf,
  gaugeDisplay,
  ruleSeverityLink,
  showComingSoonBadge,
} from "../audit-summary";

const counts = (critical: number, warning: number, ok: number) => ({ critical, warning, ok });

describe("buildRings", () => {
  it("orders the rings ok, warning, critical and divides each count by the total", () => {
    expect(buildRings(counts(1, 2, 3), 6)).toEqual([
      { percent: 0.5, strokeClass: "stroke-lime-500", trackClass: "stroke-lime-200" },
      { percent: 2 / 6, strokeClass: "stroke-amber-600", trackClass: "stroke-amber-200" },
      { percent: 1 / 6, strokeClass: "stroke-red-600", trackClass: "stroke-red-200" },
    ]);
  });

  it("draws no track for a severity without findings", () => {
    const [ok, warning, critical] = buildRings(counts(0, 0, 4), 4);
    expect(ok).toMatchObject({ percent: 1, trackClass: "stroke-lime-200" });
    expect(warning).toMatchObject({ percent: 0, trackClass: undefined });
    expect(critical).toMatchObject({ percent: 0, trackClass: undefined });
  });

  it("keeps three empty rings for a total of 0 instead of dividing by zero", () => {
    const rings = buildRings(counts(0, 0, 0), 0);
    expect(rings.map((ring) => ring.percent)).toEqual([0, 0, 0]);
    expect(rings.map((ring) => ring.trackClass)).toEqual([undefined, undefined, undefined]);
  });

  it("divides by 1 when the total is 0 but the counts are not, so the percentage exceeds 1", () => {
    // Inconsistent input (count without total); the ring receives 3, it is not clamped.
    expect(buildRings(counts(3, 0, 0), 0)[2]).toMatchObject({ percent: 3, trackClass: "stroke-red-200" });
  });

  it("does not clamp a count above the total", () => {
    expect(buildRings(counts(0, 0, 5), 2)[0]?.percent).toBe(2.5);
  });
});

describe("cardDisplay", () => {
  it("shows the critical count when there is one, ahead of warning and ok", () => {
    expect(cardDisplay(counts(2, 3, 4), 9)).toEqual({ text: "2/9", class: "text-red-600" });
  });

  it("shows the warning count when nothing is critical", () => {
    expect(cardDisplay(counts(0, 3, 4), 7)).toEqual({ text: "3/7", class: "text-amber-600" });
  });

  it("shows the ok count when nothing is critical or a warning", () => {
    expect(cardDisplay(counts(0, 0, 4), 4)).toEqual({ text: "4/4", class: "text-lime-600" });
  });

  it("shows the number 0 in grey for a total of 0", () => {
    expect(cardDisplay(counts(0, 0, 0), 0)).toEqual({ text: 0, class: "text-stone-600" });
  });

  it("shows the number 0 in the severity colour for a total of 0 with a critical count", () => {
    // Inconsistent input: the colour follows the count, the text follows the total.
    expect(cardDisplay(counts(1, 0, 0), 0)).toEqual({ text: 0, class: "text-red-600" });
    expect(cardDisplay(counts(0, 1, 0), 0)).toEqual({ text: 0, class: "text-amber-600" });
  });
});

describe("gaugeDisplay", () => {
  it("picks the severity like the card", () => {
    expect(gaugeDisplay(counts(1, 1, 1), 3)).toEqual({ text: "1/3", class: "text-red-600" });
    expect(gaugeDisplay(counts(0, 2, 1), 3)).toEqual({ text: "2/3", class: "text-amber-600" });
    expect(gaugeDisplay(counts(0, 0, 3), 3)).toEqual({ text: "3/3", class: "text-lime-600" });
  });

  it("shows 0/0 in green for an empty total, unlike the card", () => {
    expect(gaugeDisplay(counts(0, 0, 0), 0)).toEqual({ text: "0/0", class: "text-lime-600" });
  });
});

describe("cardStatusText", () => {
  it.each([
    [counts(1, 0, 0), 5, "Critical issues detected"],
    [counts(1, 2, 3), 6, "Critical issues detected"],
    [counts(0, 1, 0), 5, "Warning issues detected"],
    [counts(0, 1, 4), 5, "Warning issues detected"],
    [counts(0, 0, 5), 5, "All good"],
    [counts(0, 0, 0), 0, "No Data"],
  ])("%j with a total of %i reads %j", (given, total, expected) => {
    expect(cardStatusText(given, total)).toBe(expected);
  });

  it("reads All good for a total above 0 without any count", () => {
    expect(cardStatusText(counts(0, 0, 0), 3)).toBe("All good");
  });

  it("names a critical count even when the total is 0", () => {
    expect(cardStatusText(counts(1, 0, 0), 0)).toBe("Critical issues detected");
  });
});

describe("links of a card", () => {
  it.each([
    ["pats", "PAT Rules"],
    ["users", "User Rules"],
    ["projects", "Project Rules"],
    ["groups", "Group Rules"],
  ] as const)("titles the %s card %j", (scope, title) => {
    expect(cardLinkTitle(scope)).toBe(title);
  });

  it("prefers an explicit header link", () => {
    expect(cardOverviewLink("/somewhere", "/audit/abc", "pats")).toBe("/somewhere");
  });

  it("appends the rules of the scope to the current path otherwise", () => {
    expect(cardOverviewLink(undefined, "/audit/abc", "users")).toBe("/audit/abc/rules/users");
  });

  it("treats an empty header link as missing", () => {
    expect(cardOverviewLink("", "/audit/abc", "pats")).toBe("/audit/abc/rules/pats");
  });

  it("builds the link of a severity from the audit id, the scope and the severity", () => {
    expect(ruleSeverityLink("abc", "pats", "critical")).toBe("/audit/abc/rules/pats?severity=critical");
    expect(ruleSeverityLink("abc", "users", "warning")).toBe("/audit/abc/rules/users?severity=warning");
    expect(ruleSeverityLink("abc", "users", "ok")).toBe("/audit/abc/rules/users?severity=ok");
  });

  it("writes a missing audit id into the link as the text undefined", () => {
    expect(ruleSeverityLink(undefined, "pats", "ok")).toBe("/audit/undefined/rules/pats?severity=ok");
  });
});

describe("cardLinksDisabled", () => {
  it("disables the links unless the caller passes false", () => {
    expect(cardLinksDisabled("pats", undefined)).toBe(true);
    expect(cardLinksDisabled("pats", true)).toBe(true);
    expect(cardLinksDisabled("users", false)).toBe(false);
  });

  it("disables the links of projects and groups even when they are asked for", () => {
    expect(cardLinksDisabled("projects", false)).toBe(true);
    expect(cardLinksDisabled("groups", false)).toBe(true);
  });
});

describe("showComingSoonBadge", () => {
  const flags = (...on: string[]) => (flag: string) => on.includes(flag);

  it("marks projects and groups while their flag is off", () => {
    expect(showComingSoonBadge("projects", flags())).toBe(true);
    expect(showComingSoonBadge("groups", flags("projects"))).toBe(true);
  });

  it("does not mark them once the flag is on", () => {
    expect(showComingSoonBadge("projects", flags("projects"))).toBe(false);
    expect(showComingSoonBadge("groups", flags("groups"))).toBe(false);
  });

  it("never marks pats and users, whatever their flag says", () => {
    expect(showComingSoonBadge("pats", flags())).toBe(false);
    expect(showComingSoonBadge("users", flags())).toBe(false);
  });
});

describe("buildStats", () => {
  const summary = { totalCriticals: 2, totalWarnings: 0, totalOks: 5 };

  it("returns three rows with the texts of the category and a colour per count", () => {
    expect(buildStats("pats", summary, 7)).toEqual([
      { value: 2, label: "PAT Rules with critical issues", color: "critical" },
      { value: 0, label: "PAT Rules with warnings", color: "default" },
      { value: 5, label: "PAT Rules are ok", color: "ok" },
    ]);
  });

  it("colours every row with its severity when each count is above 0", () => {
    const stats = buildStats("users", { totalCriticals: 1, totalWarnings: 1, totalOks: 1 }, 3);
    expect(stats.map((stat) => stat.color)).toEqual(["critical", "warning", "ok"]);
  });

  it("returns nothing for a total of 0", () => {
    expect(buildStats("pats", summary, 0)).toEqual([]);
  });

  it("uses empty labels for a category without texts", () => {
    const stats = buildStats("nothing" as Category, summary, 7);
    expect(stats.map((stat) => stat.label)).toEqual(["", "", ""]);
  });
});

describe("countsOf", () => {
  it("renames the summary counts", () => {
    expect(countsOf({ totalCriticals: 1, totalWarnings: 2, totalOks: 3 })).toEqual(counts(1, 2, 3));
  });
});
