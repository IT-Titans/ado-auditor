import { affectedRulesText } from "~/constants/texts";
import { categoryLabels } from "~/constants/labels";

export type SeverityCounts = {
  critical: number;
  warning: number;
  ok: number;
};

export type SummaryDisplay = {
  /** The number `0` (not a string) when there is nothing to count. */
  text: string | number;
  class: string;
};

/**
 * The three rings of a summary gauge, from the inside out: ok, warning, critical.
 *
 * A total of 0 divides by 1, so every ring is 0 and none draws a track. A count above the
 * total is not clamped; the ring receives a percentage above 1.
 */
export function buildRings(counts: SeverityCounts, total: number): Ring[] {
  const divisor = total ? total : 1;
  const critical = counts.critical / divisor;
  const warning = counts.warning / divisor;
  const ok = counts.ok / divisor;

  return [
    {
      percent: ok,
      strokeClass: "stroke-lime-500",
      trackClass: ok > 0 ? "stroke-lime-200" : undefined,
    },
    {
      percent: warning,
      strokeClass: "stroke-amber-600",
      trackClass: warning > 0 ? "stroke-amber-200" : undefined,
    },
    {
      percent: critical,
      strokeClass: "stroke-red-600",
      trackClass: critical > 0 ? "stroke-red-200" : undefined,
    },
  ];
}

/**
 * The text in the middle of a scope card: the count of the worst severity that is present,
 * as `count/total`. Critical wins over warning, warning over ok. Without any total the text
 * is the number 0, whatever the counts are.
 */
export function cardDisplay(counts: SeverityCounts, total: number): SummaryDisplay {
  const hasTotal = total !== 0;
  if (counts.critical > 0) {
    return {
      text: hasTotal ? counts.critical + "/" + total : 0,
      class: "text-red-600",
    };
  }
  if (counts.warning > 0) {
    return {
      text: hasTotal ? counts.warning + "/" + total : 0,
      class: "text-amber-600",
    };
  }
  return {
    text: hasTotal ? counts.ok + "/" + total : 0,
    class: hasTotal ? "text-lime-600" : "text-stone-600",
  };
}

/** The same as `cardDisplay` for the gauge of a detail page, which has no "nothing counted" case. */
export function gaugeDisplay(counts: SeverityCounts, total: number): SummaryDisplay {
  if (counts.critical > 0) {
    return { text: counts.critical + "/" + total, class: "text-red-600" };
  }
  if (counts.warning > 0) {
    return { text: counts.warning + "/" + total, class: "text-amber-600" };
  }
  return { text: counts.ok + "/" + total, class: "text-lime-600" };
}

export function cardStatusText(counts: SeverityCounts, total: number): string {
  if (counts.critical > 0) return "Critical issues detected";
  if (counts.warning > 0) return "Warning issues detected";
  if (total === 0) return "No Data";
  return "All good";
}

/** The title of a card and the label of its links, for example "PAT Rules". */
export function cardLinkTitle(scope: Scope): string {
  return categoryLabels.get(scope) + " Rules";
}

/**
 * Where the title of a card leads: an explicit link wins, otherwise the rules of the scope
 * below the current path.
 */
export function cardOverviewLink(
  headerLink: string | undefined,
  currentPath: string,
  scope: Scope
): string {
  if (headerLink) return headerLink;
  return currentPath + "/rules/" + scope;
}

/**
 * Whether the links of a card are switched off. They are off unless the caller passes
 * `false` explicitly (the landing page passes `true`, the audit overview passes nothing and
 * therefore gets no links), and always off for the scopes that have no rules yet.
 */
export function cardLinksDisabled(
  scope: Scope,
  ruleLinksInactive: boolean | undefined
): boolean {
  return ruleLinksInactive !== false || scope === "projects" || scope === "groups";
}

/** Whether a card carries the "Coming Soon" badge: only the two scopes with a feature flag, while it is off. */
export function showComingSoonBadge(
  scope: Scope,
  isEnabled: (flag: string) => boolean
): boolean {
  return (
    (scope === "projects" && !isEnabled("projects")) ||
    (scope === "groups" && !isEnabled("groups"))
  );
}

/**
 * The link to the rules of one scope filtered by severity. The audit id is appended as it
 * comes from the route, so an id that is missing ends up in the link as the text "undefined".
 */
export function ruleSeverityLink(
  auditId: string | string[] | undefined,
  scope: Scope,
  severity: Severity
): string {
  return "/audit/" + auditId + "/rules/" + scope + "?severity=" + severity;
}

/** The three rows of the stat list next to a gauge. Empty when there is nothing to count. */
export function buildStats(
  category: Category,
  summary: SummaryCounts,
  total: number
): Stat[] {
  if (total === 0) return [];

  const texts = affectedRulesText.get(category);
  return [
    {
      value: summary.totalCriticals,
      label: texts?.critical ?? "",
      color: summary.totalCriticals > 0 ? "critical" : "default",
    },
    {
      value: summary.totalWarnings,
      label: texts?.warning ?? "",
      color: summary.totalWarnings > 0 ? "warning" : "default",
    },
    {
      value: summary.totalOks,
      label: texts?.ok ?? "",
      color: summary.totalOks > 0 ? "ok" : "default",
    },
  ];
}

/** The rule counts of a summary in the shape the helpers above take. */
export function countsOf(summary: SummaryCounts): SeverityCounts {
  return {
    critical: summary.totalCriticals,
    warning: summary.totalWarnings,
    ok: summary.totalOks,
  };
}
