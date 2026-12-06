# Testing, coverage and evidence guide

This is the test project's operating guide. Tests exercise application behavior; coverage shows
which application lines/branches ran. A high percentage does not prove correct assertions, provider
interoperability or Windows notification delivery. Use the [coverage agent](TEST_COVERAGE_AGENT.md)
to run a scoped measurement and refresh the visual reports.

[![Test layers and evidence boundaries](diagrams/test-layers.svg)](diagrams/test-layers.svg)

## Test types and their boundaries

Agent SQL Server integration tests use `TestType=Integration` and the same trusted
`Backend__SqlConnectionString` test-instance setting; each owns only a uniquely named database.
Agent SQLite POC tests remain `Persistence` or `Component` and require no SQL instance.

Every .NET test class has a native xUnit `TestType` trait. Existing `Category=Integration` selectors
remain supported. Trait strings are framework metadata, not application enums or a custom runner.

| TestType / group       | Exercises                                                                             | External boundary                                      | What passing establishes                                                          |
| ---------------------- | ------------------------------------------------------------------------------------- | ------------------------------------------------------ | --------------------------------------------------------------------------------- |
| `Unit`                 | Domain transitions, command validation, canonical contracts, configuration            | No database/network required                           | Application rules and contract edge cases                                         |
| `Component`            | Real application hosts/adapters, source authorization, push sender, process startup   | Controlled HTTP/provider responses or local process    | Application wiring, requests, recovery classification and UI/service contracts    |
| `Persistence`          | Agent admission, SQLite schema, capacity, leases and queue workers                    | Real isolated SQLite files; controlled transport       | Durable state, atomicity, constraints and ownership                               |
| `Compatibility`        | OpenIddict/TLS framework interoperability                                             | Probe issuer/transport and test-scoped trust           | Dependency behavior; not application ingestion or production authorization wiring |
| `Integration`          | Backend commands, auth, reads, ingestion, outbox/push recovery and deployed endpoints | Real SQL Server, identity middleware and trusted HTTPS | Provider behavior and observable application outcomes                             |
| Angular unit/component | Actual Angular classes, templates, forms, guards and state owners                     | TestBed HTTP, clock, SignalR or browser APIs           | DOM/state/request behavior under controlled success, failure and races            |
| Playwright browser     | Production SPA, real APIs, service worker and navigation                              | Running authorized HTTPS stack and Edge                | Browser workflows in the recorded served build                                    |
| Provider / manual      | Real Web Push, all-browser-process exit and physical click                            | Browser push service and Windows user observation      | Only the observed delivery conditions; no synthetic percentage                    |

Pure dependency probes retain the `Compatibility` label. Application regressions must call the
production owner rather than a test-only copy of its rules. The authenticated ingestion validation
test uses the real route/service; sign-in tests use the real form and antiforgery HTTP flow.

Keep the system under test real. Mock or intercept only an external boundary, then assert actual
requests, UI, state or persisted outcomes. Recovery tests must prove completion of seeded work, not
just that another query ran. Push crypto checks independently decrypt the emitted RFC 8291 payload
and verify the RFC 8292 VAPID signature/claims with framework crypto APIs; corrupted input must fail.

## Prerequisites and safe execution

Use pinned SDK/Node versions and trusted certificates from the
[application setup guide](../docs/APPLICATION_SETUP.md#verification). Restore packages with the existing
commands. SQL integration requires `Backend__SqlConnectionString` in the test process, permission to
create/remove uniquely named test databases, configured machine credentials and the running services
for deployment tests. Never print credentials or save them in reports. Native Windows setup is
documented [separately](../docs/WINDOWS_NATIVE.md).

The SQL fixtures remove only their uniquely named databases. Browser outage scenarios can stop SQL,
Backend or Agent: run them sequentially on an isolated target or under existing authorization, never
alongside provider tests. Do not reset shared databases, volumes or profiles to get a green run.
Follow the [browser QA plan](../docs/QA_TEST_PLAN.md) for selected cases and human prerequisites.

## Run .NET coverage by type

From the repository root, build once. Then change into `tests`; its SDK-generated
`dotnet-tools.json` pins ReportGenerator. Existing `.runsettings` owns collector scope and endpoint
settings. Microsoft Code Coverage is already supplied by the test SDK.

Application metrics exclude generated EF migrations and snapshots in `Migrations`,
`SqliteMigrations` and `SqlServerMigrations`, as well as build-generated `obj` source. Provider tests
still execute migrations and verify their resulting schemas. Keep hand-written application source
in the measured scope; retain existing risk thresholds when addressing complexity or CRAP scores.

```powershell
dotnet restore FieldEventManagement.slnx --locked-mode
dotnet build FieldEventManagement.slnx --no-restore
cd tests
dotnet tool restore
$runId = Get-Date -Format 'yyyyMMdd-HHmmss'
$types = 'Unit', 'Component', 'Persistence', 'Compatibility'
foreach ($type in $types) {
  dotnet test ../FieldEventManagement.slnx --no-build --settings ../.runsettings `
    --filter "TestType=$type" --logger trx --results-directory "TestResults/coverage/$runId/$type"
  if ($LASTEXITCODE -ne 0) { throw "The $type test run failed; retain its evidence." }
  dotnet reportgenerator "-reports:TestResults/coverage/$runId/$type/*/*.cobertura.xml" `
    "-targetdir:TestResults/coverage/$runId/$type/report" `
    "-historydir:TestResults/coverage/history/$type" `
    "-reporttypes:Html;Badges;SvgChart;MarkdownSummaryGithub;JsonSummary" `
    "-title:$type application coverage"
  if ($LASTEXITCODE -ne 0) { throw "The $type coverage report failed." }
}
```

After confirming provider prerequisites, run the `Integration` selector into a separate directory
under the same run ID and pass that directory to the same ReportGenerator command. Do not silently
skip a failing provider suite. For one type, set `$types` to that single value. A type can have no
cases in one assembly; the solution must still discover cases overall.

For Integration, the test process needs `Backend__SqlConnectionString` with trusted SQL encryption
and `MachineAuthentication__Issuer`, `MachineAuthentication__ClientId` and
`MachineAuthentication__ClientSecret` matching the running demo. The issuer is its public HTTPS
identity, normally `https://localhost:5001/`. `.runsettings` supplies the three local application
URLs. Root `.env` values are not automatically loaded by `dotnet test`: provide the settings through
your terminal/IDE environment without printing credentials. Never weaken TLS to satisfy a test.

Reports contain HTML drill-down views, generated SVG line/branch badges and a coverage chart.
`SummaryGithub.md` is suitable for CI summaries; `Summary.json` supports machine inspection. Tool
formats are owned by [ReportGenerator](https://github.com/danielpalme/ReportGenerator/wiki/Output-formats).
No replacement test runner, hand-calculated percentage or custom SVG coverage renderer is involved.
ReportGenerator keeps chart snapshots in `TestResults/coverage/history/<type>`; this history is
ignored run evidence, not a guide log. A fresh CI runner initially has one measured point.

Each report measures the same included application source against a different selected suite. A
low unit-only Backend percentage is expected for SQL-dependent business paths. Do not add or
average type percentages. To show combined coverage, pass the explicit reports from those types
to ReportGenerator in a separately titled **combined** report. Use only one run ID. Avoid recursive
globs over previous runs, rendered reports or TRX `In` intermediate copies.

## Angular coverage in the test project report

From `tests`, use the existing Angular builder. Its raw coverage stays in the framework's configured
client output; the consolidated HTML/SVG presentation lives in this test project's run directory.

```powershell
npm test --prefix ../client
if ($LASTEXITCODE -ne 0) { throw 'Angular tests failed; do not publish a successful report.' }
dotnet reportgenerator "-reports:../client/coverage/field-event-management-client/lcov.info" `
  "-targetdir:TestResults/coverage/$runId/Angular/report" `
  "-sourcedirs:../client" "-historydir:TestResults/coverage/history/Angular" `
  "-reporttypes:Html;Badges;SvgChart;MarkdownSummaryGithub;JsonSummary" `
  "-title:Angular unit and component coverage"
```

The Angular console/JSON additionally exposes statement/function percentages. All handwritten
application TypeScript stays included, even when no spec imports it. Generated SDK and test code
are excluded. Frontend coverage and .NET coverage use different instrumentation/denominators:
keep their percentages separate.

## Visual reports and refresh flow

[![Coverage execution and graphic refresh](diagrams/coverage-flow.svg)](diagrams/coverage-flow.svg)

```mermaid
flowchart LR
    Scope[Choose type and authorized dependencies] --> Run[Native xUnit or Angular runner]
    Run --> Result{Run passed?}
    Result -->|No| Retain[Retain failure results and investigate]
    Result -->|Yes| Raw[Cobertura / LCOV and test results]
    Raw --> Report[ReportGenerator]
    Report --> Html[HTML drill-down]
    Report --> Svg[Generated SVG badges and chart]
    Report --> Summary[Typed percentage summary]
```

Open `TestResults/coverage/<run-id>/<type>/report/index.html` after the run. Graphics and summaries
are generated evidence under Git-ignored `TestResults`; do not commit them as permanent guide badges.
The static SVGs alongside this guide explain current methods and contain no run counts or dated fix
history. Dated measurements, bug findings and verification belong in the
[quality record](../docs/QUALITY_REVIEW.md) and monthly changelog. Browser/manual groups get test
results and observations, not a fabricated source-coverage percentage. A source-reviewed or skipped
browser test must not be presented as executed.

CI runs native test-type selectors and retains their HTML/SVG coverage artifacts independently.
The separate Grpc/Rest provider matrix owns integration results. See the
[workflow configuration](../.github/workflows/ci.yml) for the actual selected scopes.
