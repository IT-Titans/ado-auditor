import { usedIcons } from "~/constants/icons";
import { linkTemplates } from "./create-link";

/**
 * The severity shown next to "Other Resources of User". The first of the summaries (in the
 * order given) that has any count decides, and within it critical wins over warning and
 * warning over ok. A critical count in a later summary does not override an ok count in an
 * earlier one.
 */
export function overallSummarySeverity(
  summaries: Array<SummaryCounts | undefined>
): Severity | undefined {
  for (const summary of summaries) {
    if (summary && summary.totalCriticals > 0) return "critical";
    if (summary && summary.totalWarnings > 0) return "warning";
    if (summary && summary.totalOks > 0) return "ok";
  }
  return undefined;
}

/** Counts the rules by severity. A rule with any other severity is not counted. */
export function countRulesBySeverity(
  rules: ReadonlyArray<Pick<BaseRule, "severity">>
): SummaryCounts {
  const totals: SummaryCounts = {
    totalCriticals: 0,
    totalWarnings: 0,
    totalOks: 0,
  };

  for (const rule of rules) {
    switch (rule.severity) {
      case "critical":
        totals.totalCriticals += 1;
        break;
      case "warning":
        totals.totalWarnings += 1;
        break;
      case "ok":
        totals.totalOks += 1;
        break;
    }
  }
  return totals;
}

/** The title of the user page; empty while there is no data. */
export function userPageTitle(user: Pick<User, "userName"> | undefined): string {
  return user ? `User: ${user.userName}` : "";
}

/** The title of the PAT page; empty while there is no data. */
export function patPageTitle(pat: Pick<Pat, "name"> | undefined): string {
  return pat ? `PAT: ${pat.name}` : "";
}

/**
 * The breadcrumbs of the user page. Without data the last label reads "User: undefined"
 * and the link points to "#".
 */
export function userBreadcrumbs(
  auditId: string,
  user: Pick<User, "id" | "userName"> | undefined
) {
  return [
    {
      icon: usedIcons.home,
      to: linkTemplates.audit.overview(auditId),
    },
    {
      label: "Users",
      icon: usedIcons.users.default,
      to: linkTemplates.audit.users.overview(auditId),
    },
    {
      label: `User: ${user?.userName}`,
      to: linkTemplates.audit.users.user(auditId, user?.id ?? "#"),
    },
  ];
}

/**
 * The breadcrumbs of the PAT page. Without data the last label reads "PAT: undefined"
 * and the link ends in the empty id.
 */
export function patBreadcrumbs(
  auditId: string,
  pat: Pick<Pat, "id" | "name"> | undefined
) {
  return [
    {
      icon: usedIcons.home,
      to: linkTemplates.audit.overview(auditId),
    },
    {
      label: "PATs",
      icon: usedIcons.pats.default,
      to: linkTemplates.audit.pats.overview(auditId),
    },
    {
      label: `PAT: ${pat?.name}`,
      to: linkTemplates.audit.pats.pat(auditId, pat?.id ?? ""),
    },
  ];
}

/**
 * The link from a PAT to the user who created it. A PAT whose owner is unknown has no such
 * link; the page shows a fixed text instead. The audit id is appended as it comes from the route.
 */
export function patCreatorLink(
  auditId: string | string[] | undefined,
  owner: { userId: string }
): string {
  return "/audit/" + auditId + "/users/" + owner.userId;
}
