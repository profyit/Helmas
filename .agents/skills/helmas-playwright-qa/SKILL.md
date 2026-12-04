---
name: helmas-playwright-qa
description: Run scoped Helmas application QA with the existing Playwright suites and baseline test plan, investigate failures and report reproducible bugs. Use for browser QA requests; automation additions or production-code fixes require the corresponding user task.
---

# Helmas Playwright QA

Read [AGENTS.md](../../../AGENTS.md), relevant
[error memory](../../../.github/memory/errors.md), the
[Playwright QA Tester procedure](../../../.github/agents/playwright-qa-tester.agent.md) and the
requested groups in [QA_TEST_PLAN.md](../../../docs/QA_TEST_PLAN.md). Those files own execution
boundaries and cases; do not maintain a competing test matrix in this skill.

## Resolve the actual run

Match the user's scope to the plan: baseline, selected feature, authorized fault/recovery, provider
or manual Windows checks. Read the selected specs/fixtures and
[Playwright configuration](../../../client/playwright.config.ts). Record source revision and dirty
scope, served build, target URL, browser/OS, prerequisites and exclusions. Do not equate a local build
with the image currently served by Compose.

Use existing trusted HTTPS and process-supplied demo credentials. The application setup guide and QA plan describe
environment loading; do not echo secrets or retain authentication-bearing traces. Resolve routine
reversible prerequisites within the existing authorization. Missing permission or credentials blocks
the dependent case; continue useful independent cases.

Inventory native tests from repository root:

```powershell
npm run test:browser --prefix client -- --list
```

For baseline requests, select the plan's smoke/routine commands. Do not substitute the broad
`--grep-invert '@provider'` suite: it also stops Backend/SQL and restarts Agent. Run authorized
shared-stack faults sequentially with one worker, outside .NET integration runs. Provider/manual
checks are separate selections, not implicit baseline additions.

## Investigate rather than hide failures

Execute the selected native Playwright commands and preserve the first failure. Narrow the failing
case, inspect the assertion and determine whether source, test or environment is responsible.
Label inferred causes. A focused rerun can clarify flakiness but cannot erase the first result.
Use existing native reporters and ignored sanitized artifacts rather than building a custom runner.

Keep QA execution separate from production fixes. Add missing specs only when the user requested
automation; follow existing fixture cleanup and account/role setup. Never reset shared volumes or
force-close the user's browser. Restore only test-owned resources and disclose retained demo data.

Use the plan's report template: case IDs, Passed/Failed/Blocked/Not run, exact commands, evidence,
cleanup and coverage limits. Real browser, provider and human OS observations establish different
claims. Store lasting evidence in the existing record; do not append run logs to the reusable plan.
