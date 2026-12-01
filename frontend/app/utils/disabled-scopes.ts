const scopes: Scope[] = ["pats", "users", "projects", "groups"];

/**
 * Adds an empty summary for every scope whose feature flag is off, so the overview still
 * shows its card (zero counters, "Coming soon"). The backend does not report those scopes.
 * A scope the backend did report is left as it is, whatever its flag says.
 */
export function withDisabledScopes(
  summaries: AuditCategory[],
  isEnabled: (flag: string) => boolean
): AuditCategory[] {
  const reported = new Set(summaries.map((summary) => summary.scope));
  const empty = scopes
    .filter((scope) => !reported.has(scope) && !isEnabled(scope))
    .map(
      (scope): AuditCategory => ({
        scope,
        totalCount: 0,
        criticalCount: 0,
        warningCount: 0,
        okCount: 0,
        items: [],
      })
    );
  return [...summaries, ...empty];
}
