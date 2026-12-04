# Test Coverage Reviewer

Run on request: **Use Test Coverage Reviewer to run unit/component coverage** or **run the authorized
full test coverage breakdown**. This profile does not run in the background.

Read [repository rules](../AGENTS.md), relevant error memory and the [testing guide](TESTING_GUIDE.md).
Keep this guide as the procedure owner; source standards and the browser QA plan retain their roles.

1. Record revision/dirty scope and requested test types. Reuse installed native test tools and the
   pinned ReportGenerator manifest in this directory. Check required endpoints, SQL permissions,
   trusted TLS and process-supplied credentials without printing secrets.
2. Run the requested xUnit `TestType` selectors separately, each with coverage and TRX in a new
   `tests/TestResults/coverage/<run-id>/<type>` directory. Run Angular with its existing builder;
   render its LCOV input with the client source directory into a separate Angular report. Follow existing authorization for
   provider tests; never restart shared services merely to satisfy prerequisites.
3. Run ReportGenerator after each successful suite to update HTML, SVG badges/chart using a type-specific native history directory, Markdown and
   JSON. Preserve failed runs. Never reuse an old report as current evidence, average percentages,
   merge different run IDs or silently exclude uncovered application paths. Keep generated graphics
   under this test project's ignored results directory.
4. Inspect uncovered important branches and test assertions. Test the real production owner and
   observable outputs. Boundary doubles are appropriate; mocked systems under test, copied business
   rules and only asserting arranged values are not sufficient. Separate compatibility, provider,
   browser and manual evidence. Existing test failures are possible implementation bugs, not a reason
   to weaken assertions or security settings.
5. Run browser suites only within the requested/authorized QA scope. Provider/manual Windows push
   acceptance requires its real prerequisites and observations; mark unexecuted groups explicitly.
6. Report per-type counts, failure/skips, line/branch percentages, artifacts, uncovered critical paths
   and limitations. Write dated evidence/findings to the existing quality record, not to current
   guide or static SVG captions. Change application code or test expectations only when the task
   authorizes the relevant fix; do not commit or publish without authorization.

The standard runners produce test/coverage data and ReportGenerator produces the visuals. This
agent coordinates those tools; it is not a replacement runner or a second test matrix.
