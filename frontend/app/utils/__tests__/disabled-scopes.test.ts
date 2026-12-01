import { describe, expect, it } from "vitest";
import { withDisabledScopes } from "../disabled-scopes";

const reported = (scope: Scope): AuditCategory => ({
  scope,
  totalCount: 3,
  criticalCount: 1,
  warningCount: 1,
  okCount: 1,
  items: [{ severity: "critical", affectedCount: 1, totalCount: 3, text: "a finding" }],
});

const only = (...on: string[]) => (flag: string) => on.includes(flag);

describe("withDisabledScopes", () => {
  it("appends an empty entry for each scope that is switched off", () => {
    const result = withDisabledScopes([reported("pats"), reported("users")], only("pats", "users"));

    expect(result.map((entry) => entry.scope)).toEqual(["pats", "users", "projects", "groups"]);
    expect(result.slice(2)).toEqual([
      { scope: "projects", totalCount: 0, criticalCount: 0, warningCount: 0, okCount: 0, items: [] },
      { scope: "groups", totalCount: 0, criticalCount: 0, warningCount: 0, okCount: 0, items: [] },
    ]);
  });

  it("keeps what the backend reported and does not overwrite by position", () => {
    const input = [reported("pats"), reported("users"), reported("projects")];

    const result = withDisabledScopes(input, only("pats", "users", "projects"));

    expect(result.slice(0, 3)).toEqual(input);
    expect(result.map((entry) => entry.scope)).toEqual(["pats", "users", "projects", "groups"]);
  });

  it("adds nothing when every scope is switched on", () => {
    const input = [reported("pats")];

    expect(withDisabledScopes(input, () => true)).toEqual(input);
  });

  it("does not add a second entry for a reported scope that is switched off", () => {
    const result = withDisabledScopes([reported("groups")], () => false);

    expect(result.filter((entry) => entry.scope === "groups")).toEqual([reported("groups")]);
  });

  it("does not change the list it was given", () => {
    const input = [reported("pats")];

    withDisabledScopes(input, () => false);

    expect(input).toHaveLength(1);
  });
});
