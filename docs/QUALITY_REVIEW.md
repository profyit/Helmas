# Quality review — findings and fix verification

## Browser CI prerequisites — 6 December 2026

- The supplied CI log showed all 22 non-provider browser cases failing before their application
  assertions: the service-worker deployment fixture could not read the runner's production
  `index.html`; the other cases failed with `ERR_CERT_AUTHORITY_INVALID` in Edge.
- Integration jobs built the SPA only inside Docker and imported the runner CA only into system
  trust. Added a runner-local `npm run build --prefix client` and an NSS CA import for the same
  runner user that launches Edge, following Chromium's Linux certificate-store procedure.
  Certificate validation and existing browser assertions remain enabled.
- The production build passes and creates `index.html` and `ngsw.json`. Executed the workflow's
  NSS provisioning commands in a disposable Debian Linux container with a read-only repository
  mount (omitting `sudo` because the container runs as root); CA initialization/import/listing pass.
  Prettier and `git diff --check` pass. No host certificate trust or shared services were changed.
- The Linux check establishes NSS import, not actual Edge navigation on the Ubuntu runner;
  GitHub-hosted browser execution remains pending. The user's package-lock edits were preserved.

## Agent fresh SQL catalog startup — 6 December 2026

- CI diagnostics showed Agent startup failing with SQL error 4060 for missing `FieldEventsAgent`.
  The connection interceptor wrapped the provider exception in `IOException`, preventing EF's
  database-existence probe from recognizing the missing catalog and creating it during migration.
- The SQL fixture previously created its catalog before calling the application initializer, masking
  the defect. Removing that precreation reproduced the exact exception in
  `tests/TestResults/agent-fresh-sql-before`. Cleanup remains limited to each fixture's unique catalog
  and tolerates a failed initializer that never created it.
- Preserve typed provider exceptions in the interceptor; normalize only connection-boundary
  `InvalidOperationException` failures. All seven SQL cases pass with application-owned fresh catalog
  creation and repeat startup, including real synchronous/asynchronous pool exhaustion. Sixteen
  persistence/recovery cases and six ingress endpoint cases also pass, retaining retryable storage
  responses and server errors for unrelated programming failures. TRX evidence is under
  `tests/TestResults/agent-fresh-sql-after` and `agent-fresh-sql-endpoints`.
- `dotnet build FieldEventManagement.slnx -c Release --no-restore` passes with no warnings/errors;
  `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` passes.
  GitHub-hosted CI has not been rerun with this fix; the local SQL tests use the existing trusted
  server and uniquely named databases without restarting services or resetting shared data.

## Regular Agent SQL Server verification — 5 December 2026

- Regular native/Docker Agent now selects `SqlServerAgentDbContext`, a separate SQL catalog and
  native `Persistence/SqlServerMigrations` history. The POC explicitly selects SQLite provider 2,
  retaining `AgentDbContext` and all previously applied SQLite migrations.
- Release solution build passed with no warnings/errors. All 236 existing Agent tests passed in
  `tests/TestResults/agent-sql-server-regression`; five real SQL tests passed in
  `agent-sql-server-host`, including the authenticated HTTP host, repeat startup, concurrent
  duplicate/capacity admission, competing leases, expired-owner fencing, retained receipts after
  cleanup, case-sensitive identity, UTF-8 payload constraints and actual server-volume probing.
  Two Backend SQLite POC regressions also passed in `agent-sql-backend-poc`.
- Both Agent contexts passed native EF model checks. Native formatting verification and Compose
  configuration validation passed. Updated owning Markdown/Mermaid and 18 SVGs; XML/path checks,
  Edge rendering and text-bound checks passed. Preview: `artifacts/agent-storage-diagrams.png`.
- Rebuilt/extracted the POC ZIP. Windows PowerShell 5.1 setup/start and demo intake passed; real
  Edge sign-in, Agent-to-Backend delivery, reload SSO, API fallback and CSP checks passed with both
  databases using SQLite. Smoke copies use existing trusted TLS files; recipient trust-dialog and
  separate-machine execution limits from the preceding POC record still apply.
- Fixed packaging's runtime-specific NuGet lock mutation using the supported `NuGetLockFilePath`
  override and copies of the normal locks under ignored artifacts. Normal locked restore was
  checked separately; regular source lock files retain their non-RID form.
- Existing native processes, SQL data and SQLite queue files were not switched/reset. Native
  user secrets still need the documented encrypted Agent SQL connection before a new regular run;
  Compose supplies it automatically. No automatic SQLite-to-SQL backlog import is implemented.

## Standalone SQLite POC verification — 5 December 2026

- Added independent Backend SQLite migrations and a Windows x64 self-contained ZIP builder.
  Ordinary SQL Server provider selection, migrations, native settings and Compose defaults remain.
- `dotnet build FieldEventManagement.slnx -c Release` passed with no warnings/errors.
  Native Release Unit/Component/Persistence runs passed 632 tests, including two real SQLite host
  tests for authentication, ingestion deduplication, workflow replay/concurrency, lease takeover
  and persistence across restart. SQL integration regression passed 185 tests; TRX evidence is in
  `tests/TestResults/standalone-sql-regression` and `standalone-poc-verified`.
- Both Backend contexts passed native EF `has-pending-model-changes` checks; SQL required its
  existing configured connection supplied privately to the design-time factory.
  `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` passed.
- Built Angular with `production,standalone`, published both apps for `win-x64 --self-contained true`,
  and extracted the generated ZIP into a fresh smoke directory. Windows PowerShell 5.1 setup and
  launcher created/migrated both databases, started both processes, and submitted a demo report.
  Edge verified real login, Agent delivery visible in the dispatcher UI, reload SSO, SPA routing,
  API 404 and absence of browser/CSP errors. Stop/restart retained the event and repeated login.
- Smoke setup used `-SkipCertificateTrust` and the existing trusted localhost certificate in the
  extracted test copy only. The shipped ZIP contains no data, private certificates or credentials;
  normal first setup generates certificates and asks to trust its own localhost certificate.
  The recipient certificate-trust dialog and execution on a separate Windows machine were not tested.
- During the initial new test, provider selection captured configuration before TestServer's late
  overrides and seeded three test users, two clients and a source/grant into the existing SQL
  database. Corrected selection now resolves final scoped options, and SQLite tests explicitly blank
  the SQL connection. Read-only audit verified the test-owned records and no associated events or
  sessions. Automatic approval rejected deletion from the existing database; cleanup is pending
  explicit user authorization. No cleanup was executed; the audited business event count was 410.

**Review date:** 28 November 2026  
**Current status — 3 December 2026:** All four code corrections are implemented and focused
regressions pass. QR-01 has injected retry-exhaustion/recovery coverage against real SQL; a sustained
external SQL outage and host-level recovery exercise was not performed in this fix pass.

**Pre-fix source recheck:** 3 December 2026. All four findings applied to that inspected implementation.
The outbox worker now lives under `Features/Outbox`; current form code uses Signal Forms, but still
reads dialog targets after confirmation and unconditionally clears the comment model after success.
That recheck did not reproduce new live failures. The later fix pass is recorded separately below.

The trigger descriptions below preserve the **pre-fix failure paths**. They do not
describe the corrected current implementation. See
[fix verification](#fix-verification--3-december-2026).

This report records the review performed using the repository's
[server](../.github/agents/server-architect.agent.md),
[client](../.github/agents/client-architect.agent.md),
[code](../.github/agents/code-review.agent.md) and
[documentation](../.github/agents/documentation-maintainer.agent.md) review guides. It is a work
record, not a change to the [architecture](ARCHITECTURE.md).

The findings are derived from source inspection. The failure scenarios below were not independently
reproduced with live SQL outages or browser interactions during this review. No application files or
live state were changed.

## Findings and current disposition

| ID    | Priority    | Finding                                                       | Status                                  |
| ----- | ----------- | ------------------------------------------------------------- | --------------------------------------- |
| QR-01 | P1 — high   | Sustained SQL outage can stop the Backend                     | Fixed; retry-exhaustion boundary tested |
| QR-02 | P2 — medium | Logout can disable a concurrently enrolled push session       | Fixed; SQL concurrency tested           |
| QR-03 | P2 — medium | Dialog confirmation can replace the version the user reviewed | Fixed; component races tested           |
| QR-04 | P2 — medium | Comment success can erase a newer unsent draft                | Fixed; deferred draft tested            |

## QR-01 — Sustained SQL outage can stop the Backend

**Locations:**

- [OutboxWorker.cs](../server/FieldEventManagement.Backend/Features/Outbox/OutboxWorker.cs)
- [PushDeliveryWorker.cs](../server/FieldEventManagement.Backend/Features/Push/PushDeliveryWorker.cs)
- [PresenceMonitor.cs](../server/FieldEventManagement.Backend/Features/Realtime/PresenceMonitor.cs)
- Retry configuration: [Program.cs](../server/FieldEventManagement.Backend/Program.cs)

**Trigger and consequence:** SQL remains unavailable long enough to exhaust EF Core's configured
retries. The worker boundaries catch `SqlException` and `DbUpdateException`, but retry exhaustion
throws the separate `RetryLimitExceededException`. It can escape a hosted worker and stop the entire
Backend under the default hosting policy. Compose has no restart policy to recover the process
automatically when SQL returns.

**Suggested correction:** Handle the classified retry-exhaustion failure at the responsible worker
boundaries. Retain durable work, preserve cancellation behavior, and resume bounded polling after
recovery. Do not hide unrelated programming errors or globally ignore all background-service
exceptions.

**Verification needed:** Add an isolated sustained-outage regression that reaches retry exhaustion,
confirms the Backend remains running, restores SQL and confirms workers resume without losing or
duplicating business effects. The existing brief outage scenario does not establish this boundary.

**Evidence basis:** Source inspection, installed EF Core 10.0.15 documentation and the framework's
[execution strategy](https://github.com/dotnet/efcore/blob/v10.0.15/src/EFCore/Storage/ExecutionStrategy.cs#L334)
and
[host defaults](https://github.com/dotnet/runtime/blob/v10.0.15/src/libraries/Microsoft.Extensions.Hosting/src/HostOptions.cs#L53).
No live sustained outage was performed.

## QR-02 — Logout can disable a concurrently enrolled push session

**Location:**
[PushSubscriptions.cs](../server/FieldEventManagement.Backend/Features/Push/PushSubscriptions.cs)

**Trigger and consequence:** Revocation checks remaining eligibility, then updates `IsEnabled=false`
separately. The following interleaving can disable a valid subscription even though enrollment
reports success:

1. Session A logs out and its binding is revoked.
2. Logout cleanup reads that no eligible binding remains.
3. Another valid session B enrolls the same user's endpoint and commits its binding.
4. Logout cleanup unconditionally disables that endpoint using its earlier decision.

The valid session can then miss push delivery. A stale unsubscribe decision can also conflict with
the newly active binding.

**Suggested correction:** Coordinate binding revocation, remaining eligibility and subscription
disable decisions atomically with enrollment. Preserve other eligible sessions and devices.
Enrollment's own transaction alone does not protect a separate revocation check followed by an
unconditional update.

**Verification needed:** Add a real relational concurrency regression controlling this ordering.
Verify the enrolled session remains enabled and native unsubscribe is not authorized while another
eligible binding exists. Retain the sequential shared-session revocation tests.

**Evidence basis:** Source-derived interleaving, not a reproduced provider or SQL concurrency test.

## QR-03 — Dialog confirmation can replace the version the user reviewed

**Locations:**

- Assignment and close/cancel confirmation:
  [event-actions.ts](../client/src/app/events/event-actions/event-actions.ts)

**Trigger and consequence:** Assignment and transition handlers read the event ID and version after
awaiting a dialog. A live refresh while the dialog is open can replace the component input.
Confirmation then submits the newer version rather than the version on which the user based the
action. For example, confirming a reassignment can overwrite another dispatcher's intervening
assignment instead of returning the intended concurrency conflict.

**Suggested correction:** Capture the target ID and expected version before opening the dialog and
retain them through confirmation. Do not submit after the owning component is destroyed. Preserve
server concurrency checks and explicit conflict refresh instead of silently adopting newer state.

**Verification needed:** Add component regressions that keep the dialog open, replace the input with
a newer version, then confirm. Assert the command retains the original target/version. Cover
reassignment and close/cancel, and ensure destroying the owner prevents subsequent submission.

**Evidence basis:** Component/dialog and live-refresh source inspection; no new browser reproduction
was performed.

## QR-04 — Comment success can erase a newer unsent draft

**Locations:**

- Reset after success: [event-actions.ts](../client/src/app/events/event-actions/event-actions.ts)
- Editable textarea: [event-actions.html](../client/src/app/events/event-actions/event-actions.html)

**Trigger and consequence:** A user submits comment A and types draft B before the request
completes. Only submission is disabled; the textarea remains editable. Successful completion
unconditionally clears the Signal Forms comment model and erases unsent draft B.

**Suggested correction:** Either prevent editing during submission through the form's supported
control state, or clear only if the current value still matches the submitted draft. Preserve draft
text on failure and conflict.

**Verification needed:** Add a DOM/form test with a deferred command result. Submit A, edit to B,
resolve success and verify B is preserved or editing was prevented. Keep coverage for ordinary
success reset and failure/conflict preservation.

**Evidence basis:** Template and asynchronous handler source inspection; no new browser reproduction
was performed.

## Checks completed during the review

| Check                                                  | Recorded outcome                             |
| ------------------------------------------------------ | -------------------------------------------- |
| Release solution build with Roslyn analysis            | Passed; zero warnings and errors             |
| Non-integration .NET tests                             | Passed: 239 total — 93 Agent and 146 Backend |
| `dotnet format --verify-no-changes --no-restore`       | Passed                                       |
| Angular strict lint and type checking                  | Passed                                       |
| Angular unit/component tests                           | Passed: 40 tests                             |
| Angular production build                               | Passed                                       |
| Prettier for the 12 edited guides                      | Passed                                       |
| Local Markdown links/anchors                           | Passed: 98 across 18 Markdown files          |
| Fences, documented npm script names and Git whitespace | Passed                                       |

The existing checks passing does not close these findings: the identified interleavings need
targeted regressions. SQL integration, live outage, production browser, real-provider and physical
Windows notification tests were not rerun in this review. No additional actionable defect was
confirmed in the cross-cutting god-class/literal review or documentation checks; that is a scoped
review result, not proof that the entire system is defect-free.

## Fix verification — 3 December 2026

- [x] QR-01: all three hosted storage boundaries catch `RetryLimitExceededException` without
      suppressing unrelated exceptions. `WorkerRecoveryTests` injects that exception and verifies each
      worker resumes successful SQL polling and remains alive. This does not simulate sustained external
      SQL unavailability or certify host-level outage recovery.
- [x] QR-02: revocation now holds a serializable transaction across binding changes, eligibility and
      disable decisions, matching enrollment isolation. `PushConcurrencyTests` covers the controlled
      eligibility/disable window and normal simultaneous cleanup/enrollment; existing binding/API tests
      still pass. Unsubscribe permission describes the committed decision, not a reservation against
      later enrollment or proof of native browser delivery.
- [x] QR-03: assignment/reassignment and Close/Cancel keep the reviewed target/version; destroyed
      owners release pending dialog subscriptions and never submit. Component tests replace input during
      confirmation and destroy owners before resolution for all four actions.
- [x] QR-04: deferred comment success clears only an unchanged submitted draft; a newer draft survives.
      DOM/Signal Forms regressions cover ordinary success, rejection and editing during a pending result.
- [ ] Extended acceptance: sustained external SQL outage/host recovery and real browser/provider
      enrollment/unsubscribe races beyond the scoped SQL tests.

The earlier check counts above remain historical review evidence. Detailed original command
transcripts and additional task notes are not included in this report; the scoped checks and
extended acceptance limits above define the evidence available here.

## Current flow documentation

Current recovery and concurrency diagrams live in the [architecture](ARCHITECTURE.md#concurrency-and-recovery-flows). This review record preserves the original findings and fix evidence; guide and SVG content describes the application's current behavior.

## Coverage and test quality audit — 4 December 2026

Coverage collection and source audit cover the dirty working tree, including the documentation
renames and new coverage settings. No application behavior or existing test expectations were
changed. All 72 test source files were inventoried and screened at their scenario, action, assertion
and test-double boundaries: 43 .NET files, 20 Angular specs and 9 Playwright specs. Detailed inspection
focused on authentication, command replay, durable admission/delivery, notification ACK/enrollment,
provider cryptography and worker recovery. This is a source audit with executed .NET/Angular evidence,
not a proof that every assertion is sufficient or every runtime interleaving is covered.

### Measured coverage and execution

| Scope                        | Passing tests | Line coverage | Branch coverage | Evidence                                                                       |
| ---------------------------- | ------------: | ------------: | --------------: | ------------------------------------------------------------------------------ |
| Agent, complete .NET suite   |           103 |        93.28% |          86.23% | Real SQLite and trusted HTTPS/issuer/transport tests                           |
| Backend, complete .NET suite |           243 |        93.35% |          79.74% | Real SQL Server fixture databases, real identity middleware and HTTP endpoints |
| Angular unit/component suite |            73 |        63.19% |          67.50% | Actual application classes/components with controlled external boundaries      |

Angular statement coverage is 62.48%; function coverage is 50.48%. Its report includes all 44
first-party application TypeScript files with executable coverage entries, including untested files.
Generated SDK/test source is excluded. .NET includes the Agent/Backend assemblies, excluding test
assemblies, dependencies, generated `obj` source and EF migration scaffolding. Migrations still run
in provider tests; their execution is not counted toward the reported application coverage.

The initial non-integration baseline passed 98 Agent and 157 Backend tests. Its line coverage was
91.98% and 41.23%, respectively; excluding SQL integration paths explains the much lower Backend
baseline. Do not compare it to the full suite as if the denominator or exercised scenarios were the
same. The full Backend run passed; four Agent tests initially failed because the launch environment
supplied no usable issuer. Repeating the complete Agent suite with its documented HTTPS issuer passed
all 103 tests. No assertion or production validation was weakened to obtain that result.

Raw local artifacts from this audit:

- `artifacts/coverage/dotnet-full/`: complete Backend results, plus the initial Agent failure record.
- `artifacts/coverage/dotnet-agent-full/`: corrected complete Agent run and coverage.
- `artifacts/coverage/dotnet-baseline/`: non-integration baseline.
- `client/coverage/field-event-management-client/`: Angular HTML, LCOV, Cobertura and JSON.

Reports are generated/ignored artifacts, not permanent acceptance badges. VSTest can retain an
intermediate copy under each TRX `In` directory; count the final reports once. CI now retains
coverage reports and renders assembly/client percentage tables. The hosted workflow itself was not
executed in this local pass. No browser suite, real Web Push provider acceptance or physical Windows
notification scenario was rerun. Existing services stayed running; SQL fixtures created/removed
only their uniquely named test databases. Outage browser scenarios must remain separate from these
provider runs.

### Findings and interpretation

| ID    | Priority | Evidence                                                                                                                                                                                                                                                                                                                                                                                                                                                              | Limit and recommended follow-up                                                                                                                                                                                                                                                                                                                                                                                                                           |
| ----- | -------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| TQ-01 | P2       | [PushPolicyTests.cs](../tests/FieldEventManagement.Backend.Tests/PushPolicyTests.cs), `NativeSenderEncryptsSignsAndClassifiesProviderResultsWithoutInlineRetries` and `ProviderResponse.SendAsync`                                                                                                                                                                                                                                                                    | The handler derives `Vapid` from the authorization scheme, and `Encrypted` from an encoding header plus plaintext absence. A corrupt ciphertext/signature can satisfy these checks. Keep the valuable status/retry tests, but add independent payload decryption and VAPID signature/claims verification before treating this as cryptographic interoperability acceptance. Real-provider browser coverage remains separate.                              |
| TQ-02 | P2       | [WorkerRecoveryTests.cs](../tests/FieldEventManagement.Backend.Tests/Integration/WorkerRecoveryTests.cs), `RetryExhaustionRetainsTheWorkerAndPollingRecovers`                                                                                                                                                                                                                                                                                                         | `Recovered` completes after the first successful database reader and assertions check task liveness. This proves resumed polling, not delivery of retained work. A future regression should create actual pending work before the injected failure and assert its final persisted outcome after recovery. Existing queue/outbox/notification tests independently cover normal completion and stale leases.                                                |
| TQ-03 | P2       | [dispatcher.guard.ts](../client/src/app/authentication/dispatcher.guard.ts), [initialize-authentication.ts](../client/src/app/authentication/initialize-authentication.ts), [browser-push.ts](../client/src/app/notifications/browser-push.ts)                                                                                                                                                                                                                        | Unit coverage is 0% for guards/one-time OAuth initialization and 32% for BrowserPush lines. Enrollment specs replace BrowserPush, so they cannot catch an incorrect endpoint-ownership check in delayed browser cleanup. Add direct wrong-role/signed-out guard and shared-initialization cases, plus account/endpoint replacement and timeout cleanup cases. Browser scenarios exercise some flows, but were not part of this unit metric or rerun here. |
| TQ-04 | P3       | [DependencyCompatibilityTests.cs](../tests/FieldEventManagement.Backend.Tests/DependencyCompatibilityTests.cs), [CarterValidationCompatibilityTests.cs](../tests/FieldEventManagement.Backend.Tests/CarterValidationCompatibilityTests.cs), [dependency-compatibility.spec.ts](../client/src/app/dependency-compatibility/dependency-compatibility.spec.ts), [GrpcTlsCompatibilityTests.cs](../tests/FieldEventManagement.Backend.Tests/GrpcTlsCompatibilityTests.cs) | These deliberately construct third-party state machines, validators, probe routes/components or TLS services. They are valid dependency/transport compatibility checks, but they can pass while application wiring is broken. Retain that classification; do not count their passing status as proof of application workflow, ingestion or UI acceptance.                                                                                                 |

No obvious application test was found that replaces its own system under test and then merely
asserts the replacement's configured return value. Most doubles sit at meaningful boundaries:

- `TransportAdapterTests` sends through actual REST/gRPC adapters and checks wire payload, bearer
  credentials, receipt validation, error classification and bounded authentication retry.
- `EventCommands` tests exercise the actual command owner, including unchanged operation/version
  replay after a lost response, prevention of another action and ignored completion after logout.
- Enrollment tests exercise the actual store and generated HTTP client, checking explicit permission
  gestures, ownership conflict handling, logout cancellation and server removal despite browser failure.
- UI tests instantiate actual components and check rendered state, DOM input/click effects, stale dialog
  data, draft preservation and teardown. A store double is appropriate for the component's own contract;
  it does not establish store/backend correctness by itself.
- SQL and SQLite suites execute real provider migrations, transactions, constraints, concurrency,
  rollback and persistence reads. Failure interceptors control the failure boundary; actual services
  and database outcomes remain under test.
- Playwright source submits through real APIs and checks actual page behavior. Response tampering,
  outages and isolated service-worker fixture releases are deliberate fault injection. Browser/OS
  provider scenarios require their documented prerequisites and human evidence.

Coverage excludes no additional application branch to hide these gaps. No arbitrary minimum target
or assertion count substitutes for reviewing scenarios and their observable outcomes.

### Test source register

The register records each reviewed source and one representative declared scenario. Parameterized
cases and additional scenarios remain in the linked source; file-level classification is not a
claim that a single example covers every case. Fixtures and helper-only files are dependencies of
these tests rather than additional test cases.

#### Agent .NET tests

| Source                                                                                                                      | Representative scenario                                                       |
| --------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------- |
| [AgentPersistenceTests](../tests/FieldEventManagement.Agent.Tests/AgentPersistenceTests.cs)                                 | InitializerIsRepeatableAndMigrationOptOutFailsOnMissingSchema                 |
| [BrokerSkeletonTests](../tests/FieldEventManagement.Agent.Tests/BrokerSkeletonTests.cs)                                     | MappingUsesAuthenticatedAclIdentityAndSharedValidation                        |
| [CanonicalPayloadTests](../tests/FieldEventManagement.Agent.Tests/CanonicalPayloadTests.cs)                                 | SharedVectorsMatchRestProtobufCanonicalJsonAndFixedHashes                     |
| [DeliveryOptionsTests](../tests/FieldEventManagement.Agent.Tests/DeliveryOptionsTests.cs)                                   | ValidConfigurationIsAccepted                                                  |
| [DurableAdmissionTests](../tests/FieldEventManagement.Agent.Tests/DurableAdmissionTests.cs)                                 | ConcurrentAdmissionHasOneIdentityAndResolvesDuplicatesBeforeFullCapacity      |
| [DurableIngressEndpointTests](../tests/FieldEventManagement.Agent.Tests/DurableIngressEndpointTests.cs)                     | HttpReceiptIsDurableAndSourceIdentityIsDerivedBeforeDuplicateCapacityHandling |
| [EnvironmentConfigurationTests](../tests/FieldEventManagement.Agent.Tests/EnvironmentConfigurationTests.cs)                 | ProductionRequiresAnExplicitBackendWhileDevelopmentHasALocalAddress           |
| [ExceptionHandlingTests](../tests/FieldEventManagement.Agent.Tests/ExceptionHandlingTests.cs)                               | BodyLimitRejectionPreservesStatusAndHidesRequestDetails                       |
| [HostSmokeTests](../tests/FieldEventManagement.Agent.Tests/HostSmokeTests.cs)                                               | BacklogAndDependencyHealthRemainSeparate                                      |
| [MachineAuthenticationIntegrationTests](../tests/FieldEventManagement.Agent.Tests/MachineAuthenticationIntegrationTests.cs) | ConcurrentRestAndGrpcCallsShareOneTokenAndRenewBeforeExpiry                   |
| [QueueDeliveryTests](../tests/FieldEventManagement.Agent.Tests/QueueDeliveryTests.cs)                                       | ExpiredLeaseIsRecoveredAndStaleOwnerCannotComplete                            |
| [ReceiptContractTests](../tests/FieldEventManagement.Agent.Tests/ReceiptContractTests.cs)                                   | TypedReceiptsPreservePublishedRestTokensAndExplicitGrpcMapping                |
| [SourceAuthenticationIntegrationTests](../tests/FieldEventManagement.Agent.Tests/SourceAuthenticationIntegrationTests.cs)   | LiveSourceIdentityIsDerivedFromTheKeyAndChunkedBodiesAreBounded               |
| [SourceAuthenticationTests](../tests/FieldEventManagement.Agent.Tests/SourceAuthenticationTests.cs)                         | AuthenticatedIdentityIgnoresSpoofedPayloadSource                              |
| [StartupValidationTests](../tests/FieldEventManagement.Agent.Tests/StartupValidationTests.cs)                               | InvalidConfigurationStopsTheActualProcessBeforeServing                        |
| [TransportAdapterTests](../tests/FieldEventManagement.Agent.Tests/TransportAdapterTests.cs)                                 | RestUsesMachineBearerEquivalentPayloadAndExpectedOutcome                      |

#### Backend .NET tests

| Source                                                                                                                  | Representative scenario                                                             |
| ----------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------- |
| [AuthenticationOptionsTests](../tests/FieldEventManagement.Backend.Tests/AuthenticationOptionsTests.cs)                 | InvalidIdentitySettingsFailWithoutDisclosingValues                                  |
| [BackendOptionsTests](../tests/FieldEventManagement.Backend.Tests/BackendOptionsTests.cs)                               | DesignTimeSqlStrategyUsesConfiguredRetryBudget                                      |
| [CanonicalContractTests](../tests/FieldEventManagement.Backend.Tests/CanonicalContractTests.cs)                         | BackendIndependentlyRecalculatesSharedCanonicalVectors                              |
| [CarterValidationCompatibilityTests](../tests/FieldEventManagement.Backend.Tests/CarterValidationCompatibilityTests.cs) | CarterUsesFluentValidationAndReturnsProblemDetails                                  |
| [CommandIdentifierTests](../tests/FieldEventManagement.Backend.Tests/CommandIdentifierTests.cs)                         | RecipientIdentitiesAreAllocatedOnDemandAndRemainStableAcrossRetries                 |
| [DependencyCompatibilityTests](../tests/FieldEventManagement.Backend.Tests/DependencyCompatibilityTests.cs)             | StatelessRejectsAnUnconfiguredTransition                                            |
| [EnvironmentConfigurationTests](../tests/FieldEventManagement.Backend.Tests/EnvironmentConfigurationTests.cs)           | EnvironmentFilesRequireAnExplicitProductionOrigin                                   |
| [EventDomainTests](../tests/FieldEventManagement.Backend.Tests/EventDomainTests.cs)                                     | EveryStateTriggerPairEnforcesDocumentedLifecycle                                    |
| [ExceptionHandlingTests](../tests/FieldEventManagement.Backend.Tests/ExceptionHandlingTests.cs)                         | BodyLimitRejectionPreservesStatusAndHidesRequestDetails                             |
| [GrpcTlsCompatibilityTests](../tests/FieldEventManagement.Backend.Tests/GrpcTlsCompatibilityTests.cs)                   | HttpsAndGrpcValidateCertificateTrustNameAndExpiry                                   |
| [HostSmokeTests](../tests/FieldEventManagement.Backend.Tests/HostSmokeTests.cs)                                         | ProblemDetailsPreserveW3cTraceCorrelation                                           |
| [AuthenticationProtocolTests](../tests/FieldEventManagement.Backend.Tests/Integration/AuthenticationProtocolTests.cs)   | RealCodePkceLoginIssuesAudienceBoundJwtAndEligibleSession                           |
| [DeploymentTests](../tests/FieldEventManagement.Backend.Tests/Integration/DeploymentTests.cs)                           | BackendHealthChecksSucceedOverTrustedHttps                                          |
| [EventAuthorizationTests](../tests/FieldEventManagement.Backend.Tests/Integration/EventAuthorizationTests.cs)           | EstablishedHubConnectionClosesWhenItsRealAccessTokenExpires                         |
| [EventIngestionTests](../tests/FieldEventManagement.Backend.Tests/Integration/EventIngestionTests.cs)                   | ConcurrentDuplicatesCommitOneEventHistoryInboxAndBothOutboxKinds                    |
| [EventWorkflowTests](../tests/FieldEventManagement.Backend.Tests/Integration/EventWorkflowTests.cs)                     | RealAssignmentWorkWaitCommentReassignmentAndClosureAreAtomicAndOldOwnerCannotReplay |
| [NotificationPipelineTests](../tests/FieldEventManagement.Backend.Tests/Integration/NotificationPipelineTests.cs)       | AckBeforeSignalSendReturnsIsDurableAndCannotBeRegressedByBookkeeping                |
| [OutboxPersistenceTests](../tests/FieldEventManagement.Backend.Tests/Integration/OutboxPersistenceTests.cs)             | ExpiredClaimsRecoverAndStaleOwnerCannotComplete                                     |
| [PushApiTests](../tests/FieldEventManagement.Backend.Tests/Integration/PushApiTests.cs)                                 | EnrollmentProtectsKeysAndOwnershipIsNeverTransferredByDeviceId                      |
| [PushConcurrencyTests](../tests/FieldEventManagement.Backend.Tests/Integration/PushConcurrencyTests.cs)                 | ConcurrentLogoutCleanupAndEnrollmentBothCompleteWithAnEligibleBinding               |
| [SqlPersistenceTests](../tests/FieldEventManagement.Backend.Tests/Integration/SqlPersistenceTests.cs)                   | FreshMigrationAndRepeatedStartupPreserveAccountsClientsAndData                      |
| [WorkerRecoveryTests](../tests/FieldEventManagement.Backend.Tests/Integration/WorkerRecoveryTests.cs)                   | RetryExhaustionRetainsTheWorkerAndPollingRecovers                                   |
| [WorkflowMigrationTests](../tests/FieldEventManagement.Backend.Tests/Integration/WorkflowMigrationTests.cs)             | NotificationScopeUpgradePreservesExistingReceiptsInboxAndAccounts                   |
| [WorkflowReadTests](../tests/FieldEventManagement.Backend.Tests/Integration/WorkflowReadTests.cs)                       | AggregatesCoverAllMatchingPagesAndRejectUnapprovedFilters                           |
| [OpenIddictCompatibilityTests](../tests/FieldEventManagement.Backend.Tests/OpenIddictCompatibilityTests.cs)             | InternalEndpointRoutingPreservesTheSingleCanonicalIssuer                            |
| [PushPolicyTests](../tests/FieldEventManagement.Backend.Tests/PushPolicyTests.cs)                                       | UntrustedSubscriptionAuthoritiesAreRejected                                         |
| [StartupValidationTests](../tests/FieldEventManagement.Backend.Tests/StartupValidationTests.cs)                         | InvalidConfigurationStopsTheActualProcessWithoutLoggingSecrets                      |

#### Angular unit/component tests

| Source                                                                                                         | Representative scenario                                                                    |
| -------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------ |
| [app.spec](../client/src/app/app.spec.ts)                                                                      | shows an accessible connection result after a user action                                  |
| [auth-callback.spec](../client/src/app/authentication/auth-callback/auth-callback.spec.ts)                     | Parameterized role/session/return-path scenarios                                           |
| [auth.interceptor.spec](../client/src/app/authentication/auth.interceptor.spec.ts)                             | attaches bearer credentials only to API paths on the configured HTTPS origin               |
| [auth.service.spec](../client/src/app/authentication/auth.service.spec.ts)                                     | serializes concurrent renewal and clears a failed session                                  |
| [redirect-storage.spec](../client/src/app/authentication/redirect-storage.spec.ts)                             | keeps tokens and claims in memory while persisting only redirect correlation               |
| [dependency-compatibility.spec](../client/src/app/dependency-compatibility/dependency-compatibility.spec.ts)   | Material input and stable Signal Forms share validation and model updates                  |
| [available-events.spec](../client/src/app/events/available-events/available-events.spec.ts)                    | submits native DOM input through FormRoot with schema-owned maximum length                 |
| [event-actions.spec](../client/src/app/events/event-actions/event-actions.spec.ts)                             | preserves a newer comment draft when the submitted comment finishes                        |
| [event-commands.spec](../client/src/app/events/event-commands.spec.ts)                                         | retains the original operation and version after a lost response and prevents a new action |
| [event-connection.spec](../client/src/app/events/event-connection.spec.ts)                                     | registers listeners before start and refreshes on initial recovery, reconnect and focus    |
| [event-grid.spec](../client/src/app/events/event-grid.spec.ts)                                                 | matches every timestamp of the picked UTC day                                              |
| [event-history.spec](../client/src/app/events/event-history/event-history.spec.ts)                             | draws one box per entry and joins consecutive boxes with a connector                       |
| [event-store.spec](../client/src/app/events/event-store.spec.ts)                                               | loads every state in the server default order with no server-side filter                   |
| [inbox-store.spec](../client/src/app/events/inbox-store.spec.ts)                                               | shows only authorized fetched messages and suppresses duplicate deliveries                 |
| [technicians.spec](../client/src/app/events/technicians/technicians.spec.ts)                                   | loads only an expanded technician and renders event links with status and priority         |
| [theme-preference.spec](../client/src/app/infrastructure/theme/theme-preference.spec.ts)                       | restores a saved dark preference and applies both Material and grid modes                  |
| [app-update.service.spec](../client/src/app/infrastructure/updates/app-update.service.spec.ts)                 | offers a reload only once the complete new version is ready                                |
| [notification-landing.spec](../client/src/app/notifications/notification-landing/notification-landing.spec.ts) | Parameterized role/session/return-path scenarios                                           |
| [push-enrollment-store.spec](../client/src/app/notifications/push-enrollment-store.spec.ts)                    | waits for an explicit enable gesture before requesting permission and enrollment           |
| [push-preferences.spec](../client/src/app/notifications/push-preferences/push-preferences.spec.ts)             | is on only while the subscription is bound to the current session                          |

#### Playwright scenarios (source review only)

| Source                                                                  | Representative scenario                                                                         |
| ----------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------- |
| [application-update.spec](../client/e2e/application-update.spec.ts)     | a real service-worker deployment prompts before reloading into the new version                  |
| [authentication.spec](../client/e2e/authentication.spec.ts)             | Angular login, memory-only tokens, reload SSO and CSRF-protected logout                         |
| [closed-browser-push.spec](../client/e2e/closed-browser-push.spec.ts)   | Windows receives push after Edge exits, then physical click opens the event                     |
| [event-ingestion.spec](../client/e2e/event-ingestion.spec.ts)           | external source reaches SQL, dispatcher grid, inbox and snackbar without reload                 |
| [event-workflow.spec](../client/e2e/event-workflow.spec.ts)             | two technicians complete offline assignment, lost response recovery, work and reassignment live |
| [frontend-quality.spec](../client/e2e/frontend-quality.spec.ts)         | theme preference persists and keyboard skip reaches main content on a narrow screen             |
| [notifications.spec](../client/e2e/notifications.spec.ts)               | event notification destinations survive sign-in and enforce current access                      |
| [technician-dashboard.spec](../client/e2e/technician-dashboard.spec.ts) | technician dashboard rows open assigned events and reconcile reassignment and cancellation      |
| [workspace.spec](../client/e2e/workspace.spec.ts)                       | production workspace connects to the independent HTTPS backend                                  |

## Test evidence strengthening — 4 December 2026

All four TQ findings have test changes and passing focused/provider evidence. No application code,
validation or existing security assertions were weakened. Existing useful compatibility tests remain
explicitly classified; passing framework probes no longer stand in for the replaced application checks.

| Finding | Correction                                                                                                                                                                                                                                                                                                                                              | Verification                                                                                                                                                                 |
| ------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| TQ-01   | `PushCryptographyTests` receives the actual sender request, independently derives the ECDH/HKDF receiver keys, authenticates/decrypts the AES-GCM record and verifies VAPID audience, subject, expiry and ES256 signature. Tampered ciphertext, wrong auth secret and a changed signed header fail verification.                                        | Independent crypto test passes against the actual production sender. The HTTP boundary is captured; encryption/signing are not replaced.                                     |
| TQ-02   | Worker recovery seeds actual outbox/device work before retry exhaustion. Tests wait for committed outbox/fanout or Sent/provider-accepted state, or observe an actual presence publication and eligible online user.                                                                                                                                    | All three worker modes pass against real SQL with injected failure and actual persisted/service outcomes.                                                                    |
| TQ-03   | Added real guard redirects using Router snapshots, one-time OAuth configuration with the real initialization entry point and direct BrowserPush ownership/replacement/timeout tests.                                                                                                                                                                    | Guards and initialization have 100% unit line/branch coverage; BrowserPush has 100% line and 96% branch coverage.                                                            |
| TQ-04   | Replaced hand-configured Stateless/InlineValidator checks with actual EventStateMachine/EventCommandValidator behavior; replaced the test-only Carter endpoint with authenticated production ingestion validation; replaced the test-only form/grid probes with actual SignIn/AuthService/antiforgery flow and production timestamp column definitions. | Application-wiring regressions pass; actual SQL/HTTP validation is classified Integration. Genuine OpenIddict/TLS dependency checks are separately classified Compatibility. |

### Verified test-type breakdown

The new native xUnit `TestType` traits cover all 44 .NET test classes. Existing Category selectors
remain intact. Each type ran separately against the same application source denominator, with a
fresh output directory. ReportGenerator 5.6.2 (test-owned SDK manifest) rendered actual HTML, SVG
badges/history chart, Markdown and JSON for every selected type. Percentages below are the native
ReportGenerator presentation; separate-type percentages are not additive.

| Type                                     | Passed / failed | Application line coverage | Branch coverage |
| ---------------------------------------- | --------------: | ------------------------: | --------------: |
| Unit                                     |         115 / 0 |                     24.8% |           23.2% |
| Component                                |         109 / 0 |                     36.8% |           38.6% |
| Persistence (SQLite)                     |          16 / 0 |                     10.5% |            5.1% |
| Compatibility                            |          14 / 0 |                        0% |              0% |
| Integration (real providers)             |          93 / 0 |                     78.2% |           60.8% |
| Combined .NET, merged from this run only |         347 / 0 |                     93.4% |           82.0% |
| Angular unit/component                   |          80 / 0 |                    69.43% |          73.33% |
| Browser/provider/manual                  |       Not rerun |             Not collected |   Not collected |

Compatibility's 0% is expected: those probes exercise dependency APIs rather than handwritten
application source. The .NET combined view is a native union of this run's covered lines, not a
sum/average. Angular's visual report uses LCOV with `-sourcedirs:../client`, preserving the native
752/1083 covered lines and 418/570 branches (shown at one decimal in ReportGenerator). The raw
Angular Cobertura conversion expanded line records during rendering, so it is not used as the
visual source. Angular's raw JSON also reports 68.35% statements and 57.41% functions.

The actual reports are under `tests/TestResults/coverage/evidence-strengthening/<type>/report/`.
Open `index.html`, `badge_linecoverage.svg`, `badge_branchcoverage.svg` or `CoverageHistory.svg`.
Generated output/history/previews stay ignored; static guide/flow SVGs and the reusable agent
procedure live under `tests/`. A small `.github/agents` bridge enables profile discovery.

Local runtime evidence includes all 347 .NET tests and 80 Angular tests. The .NET split run used
the existing trusted SQL/HTTP services and disposable fixture databases without restarting shared
services. Browser/OS/provider acceptance was not rerun. Hosted CI changes are configured, not claimed
as executed. Keep these measured limits when invoking the new coverage profile.

Final checks: full `npm run verify --prefix client`, .NET format verification, 215 documentation
file links, static SVG XML and native browser rendering of both diagrams and the generated combined
HTML report passed. Preview captures are retained under the same ignored test run directory.

## Coverage Reviewer refresh — 4 December 2026

Run ID: `coverage-20261204192629Z`. Source revision: `d72d9f8`, with the existing uncommitted test-strengthening,
classification, CI, agent and guide changes. Revision and complete dirty-path evidence are retained
in the ignored run directory. This refresh changed no application code, test source or expectations.

The solution built with zero warnings/errors. The pinned local ReportGenerator restored successfully.
Native xUnit coverage ran separately by TestType; Angular used the normal CLI builder. All tests
passed with no failed/skipped cases in the executed groups.

| Group                  | Passed | Line coverage | Branch coverage |
| ---------------------- | -----: | ------------: | --------------: |
| Unit                   |    115 |         24.8% |           23.2% |
| Component              |    109 |         36.8% |           38.6% |
| SQLite persistence     |     16 |         10.5% |            5.1% |
| Compatibility          |     14 |            0% |              0% |
| Integration            |     93 |         78.1% |           60.8% |
| Combined .NET          |    347 |         93.4% |           82.0% |
| Angular unit/component |     80 |        69.43% |          73.33% |

Combined .NET is a native merge of this run's five explicit input groups: 3453/3696 lines and
1615/1969 branches. Type percentages are not additive. Angular retains the native 752/1083 lines,
418/570 branches, 68.35% statements and 57.41% functions; its visual display rounds to one decimal.
Its raw LCOV, Cobertura and JSON summary were preserved under this run's Angular/raw directory
before rendering. Compatibility's zero application coverage remains correctly visible.

Refreshed reports, SVG badges, history charts, Markdown and JSON summaries:
`tests/TestResults/coverage/coverage-20261204192629Z/<group>/report/`. Combined and Angular HTML reports and the
type badges were rendered/visually inspected; all 441 generated SVG files parsed and every report
contains its expected HTML, line/branch badges, history chart and summaries. Generated history and
previews remain ignored under the test project.

Focused assertion review confirmed the independent crypto and persisted worker recovery checks are
still exercised. Guard and one-time initialization line/branch coverage remains 100%; BrowserPush
line coverage is 100% and branch coverage 96%. Assignment-request and event-detail page components
remain unexecuted by the unit/component metric; separate browser scenarios do not raise that metric.

The running trusted SQL/HTTP stack was reused and SQL fixture databases remained isolated. Shared
services were not restarted or reset. Browser, real push-provider and physical Windows acceptance
were not executed; hosted CI was not executed. Existing source changes were preserved.

## Missing-test completion and assertion review — 4 December 2026

Run ID: `missing-tests-20261204200218Z`. Final source revision: `77c7ad2`, with this task's
uncommitted tests, three narrow production changes and owning documentation updates. The user
committed earlier work during execution. Revision and dirty-path snapshots remain in the ignored
run directory; unrelated documentation work and the existing assignment-document deletion were
preserved.

Added 152 .NET cases and 33 Angular cases relative to the previous refresh. All 499 .NET and 113
Angular cases passed, with no failed or skipped cases. Native xUnit traits still define the same
five .NET test types. The two empty-project selector results contain zero cases and are not counted
as skipped tests. No coverage exclusions, thresholds or test classifications were changed to raise
the percentages.

| Group                  | Passed | Line coverage | Branch coverage |
| ---------------------- | -----: | ------------: | --------------: |
| Unit                   |    226 |         26.7% |           28.5% |
| Component              |    109 |         36.8% |           38.6% |
| SQLite persistence     |     16 |         10.5% |            5.1% |
| Compatibility          |     14 |            0% |              0% |
| Integration            |    134 |         79.9% |           63.7% |
| Combined .NET          |    499 |         95.0% |           86.6% |
| Angular unit/component |    113 |        90.18% |          83.30% |

Combined .NET is the union of this run's five inputs: 3513/3696 lines and 1707/1969 branches,
compared with the previous 93.4% lines and 82.0% branches. Unit alone remains a deliberately
separate whole-application measurement, previously 24.8% lines and 23.2% branches. The integration
suite supplies much of the application coverage; **95% is not unit-test coverage**. Compatibility
probes do not execute handwritten application source. Angular's native totals are 992/1100 lines,
559/671 branches, 87.41% statements and 77.34% functions; ReportGenerator truncates its percentage
display to one decimal. Its visual input is the preserved LCOV, not the expanded Cobertura conversion.

### Scenarios and assertion quality

- Receipt tests supply independent wire fixtures, reject malformed/mismatched acknowledgement IDs,
  timestamps and dispositions, and verify UTC mapping and preserved independent event/message IDs.
  Expected receipts are not generated by the same mapping being tested.
- Production gRPC runs through ASP.NET routing, machine authentication/authorization, validators,
  real ingestion and SQL persistence. Create, replay and conflicting content assert exactly one
  event, history entry and inbox notification. Invalid input/unauthorized sources assert no event.
  A SQL interceptor injects retry exhaustion at the provider boundary and verifies safe Unavailable
  mapping without provider details; it does not mock ingestion or invent its result.
- Configuration tests cover malformed origins, URI forms, credentials, lifetimes, budgets and push
  keys against the real validators. Independent invalid values keep unrelated settings valid where
  possible. Demo-seed tests use SQL and prove invalid/disabled settings preserve existing user
  password hashes and source grants, rather than only checking a thrown exception.
- Event-query sorting covers all five supported keys in both directions through HTTP/SQL, with
  independently seeded rows and deterministic distinct timestamps. Expected ordering is explicit.
- Angular pages run their real templates, stores, generated HTTP clients, child controls and AG Grid.
  DOM actions verify version-preserving assignment decisions, stale-read cancellation, pagination,
  retry, access loss and logout cleanup. Inbox tests distinguish delivery acknowledgement from
  explicit marking as read and verify both roles' event links. JSDOM uses AG Grid's native global
  column-virtualization option so action columns exist without a layout engine.
- Workspace tests exercise the visible uncertain-command retry, preserving the original operation
  and version, push invalidation, request/subscription teardown and actual route-activation focus.
  Material dialogs run through the real dialog service and overlay: required selection, offline
  technician/workload display, paging selection reset, API failure/retry, close cancellation and
  explicit confirm/keep results. No snapshots substitute for behavior assertions.
- OAuth tests cover concurrent same-client initialization and independent Angular injectors.
  SignalR lifecycle tests inject a transport-boundary double into the real connection service;
  another test constructs the actual production SignalR client and checks its configured URL and
  disconnected initial state. This checks application wiring without opening a network connection.

These are scenario/assertion reviews, not mutation-testing evidence. Boundary doubles remain for
HTTP, SignalR transport, auth state and external navigation where those dependencies are outside
the tested owner. The application owners themselves are executed, not replaced with arranged answers.

### Defects exposed and corrected

Windows CNG can throw `PlatformNotSupportedException` for invalid P-256 parameters. Push option
validation now returns a safe failure for that case. OAuth startup is memoized per injected client
with a WeakMap, preventing one injector's promise from suppressing another client's initialization.
SignalR construction now uses a native Angular injection token with the same production URL,
current-token callback and reconnect/logging settings; tests replace only the transport instead of
relying on import-order-sensitive module mocks. Existing lifecycle semantics are retained. Current
architecture/client instructions and admitted error-memory lessons describe the applicable boundaries.

### CRAP and remaining limits

| Method                                      | Previous CRAP | Current CRAP | Current cyclomatic complexity |
| ------------------------------------------- | ------------: | -----------: | ----------------------------: |
| Backend ProtobufEventMapping.IsValidReceipt |           156 |           12 |                            12 |
| IngestionGrpcService.SubmitEvent            |           110 |           10 |                            10 |
| DemoDataSeeder.Validate                     |            65 |           42 |                            42 |

All three now have 100% method line and branch coverage. The remaining large scores include
AuthenticationOptionsValidator.Validate (60), DeliveryOptionsValidator.Validate (58),
WorkflowNotifications.AddAsync (56) and BackendOptionsValidator.Validate (46). Scores at the
cyclomatic-complexity value cannot be reduced by adding more coverage alone; cohesion/simplification
is a separate implementation task. This work does not claim every hotspot is resolved.

Uncovered .NET paths still include real DNS/socket/provider failure paths, design-time EF factory
code, some health-check/registration paths and workflow endpoint branches. Angular still has
unexecuted bootstrap/route declaration and authentication-shell code plus remaining conditional
branches. Browser suites, live Web Push/Windows delivery and hosted CI were not executed by this
run. Native Material/AG Grid DOM tests do not establish browser layout or physical delivery.

### Commands and artifacts

Executed the native `dotnet test` TestType selections with the configured Microsoft Code Coverage
collector and TRX output, then pinned `dotnet reportgenerator` separately for each group and the
same-run union. The existing trusted SQL/HTTP stack was reused; disposable fixture databases were
isolated and shared services were not restarted. Final `npm run lint --prefix client`,
`npm run typecheck --prefix client` and `npm test --prefix client` passed. The full frontend verify
command (including production build) and .NET format verification also passed during this task;
subsequent changes added tests only.

Current HTML, badges, history SVG, Markdown and JSON reports are under
`tests/TestResults/coverage/missing-tests-20261204200218Z/<group>/report/`. Angular raw LCOV,
Cobertura/JSON and the final test log are retained in the same run. Earlier failed attempts and
reports remain available; they are not merged into the current figures.

Final artifact checks: all seven report groups contain HTML, line/branch SVG badges, coverage-history
SVG and JSON/Markdown summaries. All 441 generated SVG files parsed. Combined and Angular reports
were rendered in headless Edge and visually inspected; preview captures remain in the run directory.
All 211 local links in the touched documentation resolved, Markdown formatting passed and
`git diff --check` passed. Final dialog tests use typed native MatDialogConfig instances and pass
the existing strict ESLint rules without suppressions.

## CRAP hotspot test improvements — 4 December 2026

Run ID: `crap-hotspots-20261204`; source revision `71343da`, plus the four new test files and
this task's dated evidence records. Application source, coverage exclusions, thresholds and existing
test classifications were unchanged. CRAP is a metric on application methods here; test source is
excluded from the application report. The review distinguished missing scenario coverage from high
cyclomatic complexity before adding cases.

Added **42 cases**: 15 unit, 19 component and 8 SQL integration. All **541 .NET cases** passed with
zero failures/skips in a fresh five-type run. The standard build and scoped `dotnet format
--verify-no-changes` checks passed with no warnings/errors. An initial build rejected formatting in
the new REST test; the native formatter corrected it before the successful build and test runs.

| Test type          | Passed | Line coverage | Branch coverage |
| ------------------ | -----: | ------------: | --------------: |
| Unit               |    241 |         27.0% |           29.6% |
| Component          |    128 |         37.1% |           39.2% |
| SQLite persistence |     16 |         10.5% |            5.1% |
| Compatibility      |     14 |            0% |              0% |
| Integration        |    142 |         80.3% |           64.3% |
| Combined .NET      |    541 |         95.7% |           87.8% |

Combined coverage is the native union of this run's five explicit inputs: 3538/3696 lines and
1730/1969 branches, up from the previous 95.0%/86.6%. Per-type figures use their own collector
branch records and must not be summed/averaged. Compatibility still exercises dependency APIs
rather than handwritten application source. No Angular source changed and its tests/coverage were
not rerun or merged into this report.

### Improved method evidence

| Method                                                  | Previous CRAP | Current CRAP | Current lines / branches | Cyclomatic complexity |
| ------------------------------------------------------- | ------------: | -----------: | ------------------------ | --------------------: |
| PushEndpointPolicy.ConnectAsync (DNS endpoint overload) |            48 |           14 | 66.67% / 80%             |                    10 |
| WorkflowEndpoints.ExecuteAsync                          |            34 |           12 | 100% / 100%              |                    12 |
| FieldEvent.RecordRequest                                |            27 |           22 | 100% / 100%              |                    22 |
| RestEventTransport.DeliverAsync                         |            49 |           48 | 96.43% / 95.83%          |                    48 |

The previous method values come from `missing-tests-20261204200218Z/Combined/report`; the current
values come from this run's combined report. The table identifies actual method drill-down values,
not assembly percentages. Some CRAP scores round to the complexity floor before every line/branch
is covered; the table keeps those coverage limits visible.

### Scenario and assertion review

- `RestDeliveryBoundaryTests` exercises the real production transport and its configured HTTP/auth
  pipeline. Null/malformed receipts, empty event IDs, wrong message IDs, missing time and unknown
  disposition remain retryable despite HTTP success. Assertions include result/error/delay and the
  absence of inline retries. A 401 followed by an independently constructed already-accepted receipt
  proves refreshed credentials carry exactly the original envelope and complete delivery after two
  calls. HTTP-date Retry-After uses a fixed clock with an explicit 37-second expectation; past/zero/
  missing hints produce no nonpositive delay. Caller cancellation reaches HTTP and propagates after
  one attempt instead of being acknowledged or converted to ordinary retry work.
- `PushConnectionBoundaryTests` exercises the real URI/DNS/public-address/connection policy with
  only DNS as the controlled boundary. Untrusted host/port combinations must fail before DNS.
  Empty or mixed private/public answers are rejected in either address order, preventing fallback
  to an apparently safe address after detecting rebinding. DNS socket failure rejects enrollment;
  cancellation propagates. A pre-cancelled public-address connection reaches the socket boundary
  without network I/O and verifies cancellation rather than requiring a real provider connection.
- `WorkflowHttpBoundaryTests` uses real ASP.NET routing, human tokens, authorization, command
  validation/services and SQL. Invalid input, missing/hidden resources, forbidden technician
  operations, stale versions and invalid transitions return exact HTTP/problem codes. The tests
  re-read SQL and assert unchanged revision/rowversion/history plus no comment or replay receipt.
  Successful HTTP replay returns one identical response and commits exactly one comment, audit
  addition and operation receipt. A newly created enabled user with no business role obtains a real
  human token and receives 403 with no comment; existing fixture users/roles are preserved.
- `RequestAuditBoundaryTests` covers all four request actions, permitted roles and required states.
  It verifies one human-stamped entry with the explicit history ID, actor, event and timestamp,
  preserved lifecycle/assignee and one revision increment. Wrong roles, disabled actors, unknown
  actions and invalid lifecycle states throw the specified error while preserving history/revision.

These tests run real application owners; expected responses are not generated by the production
mapping under test. External HTTP/DNS responses are controlled, not claims of successful provider
interoperability. The review checked meaningful outcomes and negative side effects; mutation testing
was not performed. No compiler/lint/analyzer suppressions or production-only test hooks were added.

### Remaining complexity and acceptance limits

AuthenticationOptionsValidator.Validate (CRAP/complexity 60), DeliveryOptionsValidator.Validate (58)
and BackendOptionsValidator.Validate (46) already have 100% line and branch coverage. Their scores
cannot fall through more coverage alone. WorkflowNotifications.AddAsync remains CRAP/complexity 56
with 100% lines and 94.64% branches. Refactoring these responsibilities is separate application work;
this test improvement does not disguise them by splitting methods or changing the report filters.

Push connection success, real socket failures/failover and NetworkStream ownership after a successful
public-provider connection remain unverified here. The policy was not weakened to allow loopback
addresses for metric gains. REST's exhausted-authentication-budget guard remains unexecuted because
the current two-attempt loop returns on the second response; no artificial test changes production
constants to force that defensive guard. Other previously recorded uncovered paths remain outside
these four targeted methods. Browser QA, actual push-provider/Windows delivery and hosted CI were
not run.

### Execution and report ownership

Commands: `dotnet build FieldEventManagement.slnx --no-restore`, targeted new-class `dotnet test`
checks, the five native `TestType` selectors with `.runsettings`/TRX, scoped native formatting
verification and pinned `dotnet reportgenerator` for each group and the same-run union. The existing
trusted SQL/HTTP stack was reused; SQL fixtures created/removed only their unique test databases.
No shared services/storage were restarted or reset and no credentials were printed.

Generated HTML, badges, coverage-history SVG, Markdown and JSON stay under
`tests/TestResults/coverage/crap-hotspots-20261204/<group>/report/`. Native logs, input coverage,
TRX, revision/dirty snapshots and visual previews remain in this ignored test-owned run directory.

All six report groups contain their expected HTML, SVG badges/history and JSON/Markdown summaries;
all 378 generated SVG files parsed. The current combined HTML summary and hotspot table were
rendered in headless Edge and visually inspected. Markdown
formatting and `git diff --check` passed. Generated previews remain in the ignored run directory.

## Remaining report hotspot refactors — 5 December 2026

The requested baseline is
`tests/TestResults/coverage/complexity-refactor-20261204-final/Unit/report/index.htm`.
The working tree was clean before this change. The original report remains historical evidence;
fresh reports use `tests/TestResults/coverage/complexity-improvements-20261205/`.

### Implemented scope and measured complexity

| Production method                                        | Baseline complexity | Current complexity |
| -------------------------------------------------------- | ------------------: | -----------------: |
| `PushSender.ClassifyFailure`                             |                  20 |                 12 |
| `LiveRecipients.EligibleAsync`                           |                  20 |                  8 |
| `SourceKeyAuthenticationHandler.HandleAuthenticateAsync` |                  18 |                 10 |
| `GrpcEventTransport.ClassifyFailure`                     |                  18 |                 14 |
| `EventQueries.Order`                                     |                  17 |                  9 |
| `EventQueries.Filter`                                    |                  16 |                 10 |
| `OperatorAuthentication.HandleAuthenticateAsync`         |                  14 |                  6 |

These are the pinned collector/ReportGenerator method measurements from matching Debug builds.
A preliminary Release run is retained under `Local`; its optimized compiler branches are not used
for the before/after comparison. The reductions include cohesive extractions, so they are not a
claim that all application decision paths disappeared. New helpers measure 2–12: the shared
`ApiKeyHeader.Read` is 12, audience matching 8, push retry parsing 10, gRPC retry parsing 4,
status filtering 4 and generic directional ordering 2.

- Both Agent authentication schemes share one owner for HTTPS, exactly one header, a nonempty key
  and the 512-character limit. Credential hashing, constant-time comparison, enabled-source checks
  and scheme-specific identities remain in their original handlers.
- Event ordering chooses each typed SQL expression once and applies direction through one helper,
  retaining the ID tie-break in the same direction. Concrete and Active status selection have a
  separate owner; all remaining filters still compose on the resulting query.
- Push and gRPC failure classification retain their existing status outcomes and expose retry-hint
  parsing as a separate concern. There are no added inline retries or changed retry budgets.
- Live audience selection avoids redundant role checks for role-selected broadcasts. Targeted
  delivery still requires matching subject and a human role. Token expiry and durable human-session
  revalidation remain in the send loop, with the original cancellation token and per-connection clock.

### Regression assertions and acceptance limits

Added 34 cases exercising both real authentication handlers through ASP.NET authentication,
including accepted 512-character keys, rejected oversized/empty/insecure/missing/duplicate headers
and the resulting identity. Transport tests assert exact disposition, error code, retry delay and
one send for absent/malformed/nonpositive/overflowing gRPC hints, positive hints and Aborted status;
push tests cover delta/date/missing hints using a fixed injected clock.

Status tests cover every concrete lifecycle state, Active and no filter. Sort tests cover every
published field and the default in both directions, including ID ties and the real SQL Server
provider's generated `ORDER BY`. `ToQueryString` proves translation without connecting; it does
not establish database execution or SQL collation behavior.

SQL integration was not run: `Backend__SqlConnectionString` is absent, the documented trusted
`tcp:localhost,14334` endpoint timed out, and the running SQLEXPRESS instance rejected a validated
encrypted connection because its certificate chain is untrusted. No certificates, trust settings,
services or shared data were changed. Existing SQL-backed workflow-read and notification-pipeline
tests remain the provider acceptance checks, including durable live-session revalidation. Browser
QA and external push delivery were not run.

The unit-only report continues to flag uncovered endpoint/database paths. Remaining leading entries
include both host entry points and `IdentityEndpoints.AddRoutes` (20), command access checks (18),
queue registration/completion, account login, workflow recipient construction and enum schema
transformation (16). Startup/route registration scores include compiler-generated delegate caching
branches; they are not evidence of equivalent business-policy branching. No report thresholds,
coverage exclusions or diagnostic settings were changed to remove these entries.

### Verification and report artifacts

| Debug test type | Passed | Failed / skipped | Application lines / branches |
| --------------- | -----: | ---------------- | ---------------------------- |
| Unit            |    287 | 0 / 0            | 29.1% / 31.6%                |
| Component       |    148 | 0 / 0            | 37.7% / 39.0%                |
| Persistence     |     16 | 0 / 0            | 9.9% / 5.2%                  |

All 451 selected tests passed. These are separate suite measurements over included application
source, not full application coverage; do not add or average their percentages. Added cases account
for 34 tests. SQL Integration and Compatibility suites were not run in this change.

Commands completed: Debug and Release `dotnet build FieldEventManagement.slnx --no-restore`
(Release adds `-c Release`), `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore`,
and separate `dotnet test FieldEventManagement.slnx --no-build --settings .runsettings --filter
"TestType=<type>" --logger trx --results-directory <group>` invocations for the three types above.
The first component invocation found one test-only clock error: `AuthenticationClock` tracks real
elapsed time rather than returning a fixed instant, so an exact date-delay assertion drifted by
milliseconds. Replacing it with a fixed test clock preserved the exact 37-second expectation;
the complete component rerun passed. The failed TRX/coverage remains under `Component`; only
`Component-final` supplies the successful component report.

Pinned ReportGenerator produced HTML, SVG badges/history, Markdown and JSON separately under
`Unit/report`, `Component-final/report` and `Persistence/report` within the new run directory.
All 189 generated SVG files parse. Headless Edge rendered the unit hotspot table and its screenshot
was visually inspected. Markdown formatting and `git diff --check` pass. No changes were committed
or staged.

## Second remaining-hotspot pass — 5 December 2026

The follow-up request authorized further application refactoring after the first pass. The tree was
clean at the start of this pass. Its baseline is the prior
`complexity-improvements-20261205/Unit` Debug measurement; new evidence lives under
`tests/TestResults/coverage/complexity-followup-20261205/`.

### Complexity outcome and responsibility changes

The full included-application collector scan found 15 methods with complexity at least 15, including
six methods outside the visible leading risk rows. The new matching Debug scan finds **zero** such
methods and a maximum complexity of **14**, including extracted helpers. Report thresholds,
source exclusions, compiler analysis and test classification are unchanged.

| Production method                               | Previous complexity | Current complexity |
| ----------------------------------------------- | ------------------: | -----------------: |
| Agent host entry point                          |                  20 |                 14 |
| Backend host entry point                        |                  20 |                 14 |
| `IdentityEndpoints.AddRoutes`                   |                  20 |                  1 |
| `BackendOptionsValidator.ValidateOrigins`       |                  20 |                 10 |
| `EventCommandService.CanCommandAsync`           |                  18 |                 14 |
| `BackendOptionsValidator.ValidateSqlConnection` |                  18 |                  8 |
| `DurableQueueRegistration.AddDurableQueue`      |                  16 |                 12 |
| `QueueDeliveryStore.CompleteAsync`              |                  16 |                  6 |
| `AccountEndpoints.LoginAsync`                   |                  16 |                  8 |
| `WorkflowNotifications.AddActorRecipients`      |                  16 |                 14 |
| `OpenApiEnumSchemaTransformer.TransformAsync`   |                  16 |                 12 |
| `DeliveryOptionsValidator.ValidateBackend`      |                  16 |                  4 |
| `EventQueries.ValidText`                        |                  16 |                  4 |
| `FieldEvent.AllowedActions`                     |                  16 |                  8 |
| `BackendRequestLimitsMiddleware.InvokeAsync`    |                  16 |                 10 |

Host diagnostics now have a focused registration owner in each existing host; pipeline ordering
is unchanged. Identity route registration groups protocol endpoints, human sessions and authorization
probes while preserving their routes, policies, rate limits and timeouts. Operator authentication
registration now belongs to Agent authentication rather than queue transport registration; the
disabled-access behavior, SHA-256 requirement and operator-ID bounds remain unchanged.

Configuration checks separate SQL transport security from authentication completeness and origin
list diagnostics from URI validation. Both validators preserve their different trailing-slash rules.
Query text limits share a null-aware length check. Domain action construction separates lifecycle
transitions from editing actions, preserving action order and terminal/actor restrictions. Request
limits separate route/budget selection from body rejection and server-feature enforcement.

### Durable invariants and regression scope

Queue completion still loads only the current unexpired owner lease in the original serializable
transaction. It applies the result, writes its audit and commits together. Delivered outcomes still
win over exhausted attempt budgets; retry hints and dead-letter semantics remain unchanged.
`ApplyResult` measures 10 and does not perform I/O or own a transaction.

Command access still allows dispatchers/current assignees first, rejects other roles, permits a
technician's initial request for a New unassigned event and checks ownership of an existing request
for create/withdraw replay. `OwnsRequestAsync` retains all three request/event/technician predicates
and the original cancellation token. Both initial execution and receipt replay still use the same
access owner; transaction scope, version recheck, stable IDs and receipt reconciliation are unchanged.
Notification routing now chooses its kind once before selecting recipients, retaining actor exclusion,
assignment-change handling and transaction-owned notification/outbox intent.

Added 16 cases: three real SQLite completion outcomes at the final attempt with exact persisted
status/timestamp, cleared lease and audit actor/attempt/error assertions; seven request-limit route
cases exercising equal/oversized lengths and segment boundaries; and six actual Agent authentication
registration cases for disabled access, valid credentials, ID bounds, digest length and nonhex input.
Existing domain/configuration tests and host OpenAPI snapshot/correlation checks remain in the selected
suites. No new test hooks, custom runners, schema migrations or SDK regeneration were introduced.

SQL Integration remains unexecuted under the previously recorded trusted-connection limitation.
Consequently, SQL-backed workflow/replay/notification behavior is source-reviewed and compiled in
this pass, not newly provider-verified. Pure extraction and unchanged predicates do not establish
SQL concurrency acceptance. Browser QA and external delivery were not run.

### Executed verification and remaining red risk scores

| Debug suite                          | Passed | Failed / skipped | Application lines / branches |
| ------------------------------------ | -----: | ---------------- | ---------------------------- |
| Unit                                 |    287 | 0 / 0            | 29.0% / 31.8%                |
| Component                            |    161 | 0 / 0            | 38.4% / 40.0%                |
| Persistence                          |     19 | 0 / 0            | 10.0% / 5.3%                 |
| Combined local union of those suites |    467 | 0 / 0            | 59.0% / 60.8%                |

All 467 selected tests pass. Debug and Release solution builds report zero warnings/errors;
`dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` and `git diff --check`
pass. Test execution uses the existing `TestType` selectors, `.runsettings`, native TRX logging and
separate result directories. The host's generated OpenAPI paths/components still match the checked-in
snapshot in the passing component suite.

Pinned ReportGenerator produced HTML/SVG/JSON/Markdown reports under `Unit/report`,
`Component/report`, `Persistence/report` and `Combined-local/report` in this pass's run directory.
The combined report uses only explicit inputs from these three successful Debug groups; it excludes
the preliminary `Probe` run and historical evidence. Its percentages represent their source-coverage
union, not a sum or average and not a claim of full application acceptance.

The unit report's highest displayed CRAP score fell from 420 to 210. All displayed complexity cells
are green, and the full collector scan independently confirms no method at or above 15. The combined
local report still has red CRAP scores up to 210 for unexecuted SQL-dependent request, enrollment,
workflow and delivery-store methods. These scores correctly retain missing runtime coverage even
after complexity is reduced. They require trusted SQL integration execution and any evidenced test
gaps to be addressed; splitting already-cohesive methods solely to hide them is not acceptance.

All 251 generated SVG files parse. Headless Edge rendered both the unit and combined local hotspot
tables; the saved screenshots were visually inspected. Markdown formatting passes. No source was
excluded from measurement, thresholds were not raised, and no changes were committed or staged.

## Complexity below ten and green combined risk scores — 5 December 2026

The follow-up request explicitly targeted complexity below 10 and green CRAP scores. The user
authorized the existing Docker SQL instance for the required provider coverage. The tree was clean
at the start of this pass. Evidence lives under
`tests/TestResults/coverage/complexity-under10-20261205/`; earlier run directories remain historical.

### Implemented and measured outcome

Matching Debug collector scans over the included Agent/Backend source show a maximum cyclomatic
complexity of **9**, down from 14. The previous measurement had **80 method entries at 10 or above**;
the new measurement has **zero**, including generated handlers and helpers. Shared contract methods
are measured in both consuming assemblies, so the entry count is not a count of unique source
functions. No report thresholds, coverage exclusions, test traits, compiler settings or diagnostics
were weakened or changed.

The combined report says **"No risk hotspots found."** Parsing its 657 method-metric rows confirms
maximum complexity **9** and maximum CRAP **16**, within the existing green range. The highest score
is `QueueForwardingWorker.DeliverAsync`; push connection handling measures CRAP 10. This result
combines real source simplification with newly executed SQL coverage, rather than claiming that
coverage gains alone changed cyclomatic complexity. Unit-only reports retain their honest uncovered
SQL paths; the green CRAP result belongs to the explicitly titled combined report.

Refactors keep decisions with their existing owners:

- Host composition delegates health registration/endpoints, API contracts and browser access to
  focused native registration methods. Route names, policies, middleware order, security headers,
  JSON settings, OpenAPI output and development-only diagnostics are preserved.
- Validation separates coordinate/timestamp structure, optional fields, identifier/digest rules,
  origin syntax, retry/polling budgets and capacity checks. Existing accepted/rejected values and
  error messages remain covered by the existing boundary matrices. Protobuf mapping retains
  nullable-field presence and exact numeric/time representations; generated SDKs are unchanged.
- Transport classification uses explicit finite status membership where appropriate and separates
  durable receipt identity from disposition/time checks and retry-hint parsing. Source authentication
  still compares every configured digest in constant time before choosing a credential. Machine-token
  acquisition, validation and cache renewal remain inside the same semaphore/cancellation boundary.
- Workflow access separates direct assignment access from request ownership. Receipt/content matching
  and stale-version reconciliation retain their original precedence, identities and predicates.
  Assignment decisions, recipient-kind selection, recipient fanout and notification intent have
  focused steps, all within the original command transaction and provider retry unit.
- Push validation, enrollment conflict checks, retry due-time calculation and unbound-endpoint disabling
  are separate concerns. Serializable enrollment/revocation transactions, ownership/expiry fences,
  maximum-attempt behavior and provider-send boundaries remain unchanged. SQLite version advancement
  and append-only guards still run before each save; capacity and startup checks preserve durable data.

### Executed suites and provider evidence

| Debug suite                                        | Passed | Failed / skipped | Application lines / branches |
| -------------------------------------------------- | -----: | ---------------- | ---------------------------- |
| Unit                                               |    287 | 0 / 0            | 29.1% / 31.9%                |
| Component                                          |    161 | 0 / 0            | 39.6% / 39.7%                |
| Persistence                                        |     19 | 0 / 0            | 10.8% / 5.6%                 |
| Compatibility                                      |     14 | 0 / 0            | 0.0% / 0.0%                  |
| SQL Integration, excluding deployed endpoint tests |    125 | 0 / 0            | 91.4% / 73.0%                |
| Combined union of the five selected groups         |    606 | 0 / 0            | 95.9% / 87.7%                |

All **606** selected tests pass without changed expectations or added test-only production hooks.
The compatibility probes do not execute included application assemblies; their zero application
coverage remains explicit. Percentages are native per-suite measurements and the same-run source
union, not sums or averages.

The Docker SQL service was already healthy on `127.0.0.1:14333`. Its existing `.env` credential was
supplied only in the test process environment, with `Encrypt=True;TrustServerCertificate=False`.
An ODBC connection probe succeeded with certificate validation enabled. SQL fixtures created and
removed only their unique test databases. The 125 passing provider cases include command replay,
HTTP errors and rollback, assignment/read authorization, notification/push concurrency, worker
recovery, schema/migration preservation and production gRPC ingestion. No shared database, volume,
certificate, trust policy or service was reset or reconfigured.

Commands completed: Debug and Release solution builds with `--no-restore`; native `dotnet format
FieldEventManagement.slnx --verify-no-changes --no-restore`; separate `dotnet test` invocations using
the four local `TestType` selectors and `.runsettings`/TRX; and Backend provider tests with
`TestType=Integration&FullyQualifiedName!~DeploymentTests` against Docker SQL. Host OpenAPI snapshot,
correlation and application wiring checks pass in the component suite. Browser/deployed endpoint
tests, Agent-to-deployed-Backend delivery and external Web Push/manual Windows delivery were not run;
the current source was not published or deployed.

### Reports and review

Pinned ReportGenerator produced separate `Unit`, `Component`, `Persistence`, `Compatibility` and
`Integration-provider` reports, plus `Combined/report/index.html`. The union uses only those five
successful Debug inputs from this run, excluding preliminary `Probe`/`Probe2` and historical reports.
All 377 generated SVG files parse. Headless Edge rendered the combined summary, which was visually
inspected and shows the empty hotspot table and measured coverage. Method metrics were inspected
across all generated class pages. Markdown formatting and `git diff --check` pass. No changes were
committed or staged.

## Unit-only policy risk improvements — 5 December 2026

The requested artifact is the unit-only report under `complexity-under10-20261205/Unit/report`,
which deliberately measures the whole included application using only unit execution. Unlike the
previous combined report, its missing endpoint, transport, worker and SQL execution remains visible.
This pass preserves that denominator and the existing reporting thresholds. The tree was clean at
the start. New evidence is under `tests/TestResults/coverage/unit-risk-improvements-20261205/`.

### Measured unit-only improvement

| Method                                           | Previous CRAP | Current CRAP |
| ------------------------------------------------ | ------------: | -----------: |
| Backend `EventPayloadValidator.HasOffset`        |            72 |            8 |
| `InvalidationKindConverter.Read`                 |            42 |            6 |
| `OpenApiEnumSchemaTransformer.TransformAsync`    |            42 |            6 |
| `OpenApiEnumSchemaTransformer.HasEnumDefinition` |            42 |            6 |
| `PushEndpointPolicy.ValidUri`                    |            72 |            8 |
| `PushEndpointPolicy.ValidAuthority`              |            42 |            6 |
| `PushEndpointPolicy.IsPublic`                    |            42 |            6 |
| `PushEndpointPolicy.ValidKeys`                   |            42 |            6 |

These eight method scores are green under unchanged thresholds. The count of red unit-only method
entries falls from **96 to 88**; the report is **not entirely green**, and its maximum score remains
72 on unexecuted methods. Unit application coverage rises from **29.1% lines / 31.9% branches** to
**30.6% / 35.7%**. The maximum measured cyclomatic complexity remains **9**.

The added tests exercise real pure production owners without a database, HTTP exchange or DNS:

- `PushEndpointValidationTests` validates exact provider/subdomain boundaries, credentials, ports,
  fragments, IP literals, URI length, IPv4/IPv6/mapped-address exclusions and valid public addresses.
  Key cases use real P-256 crypto and reject malformed base64, length, prefix, curve point and auth
  material. Its resolver throws if pure URI validation ever tries DNS.
- `OpenApiEnumSchemaTests` verifies numeric values and names, nullable enum types, preservation of
  unrelated extensions, empty metadata and existing enum/union definitions. Primitive schemas remain
  unchanged. It invokes the real transformer directly with the pinned native context type.
- `InvalidationContractTests` checks numeric and legacy persisted names, numeric writes and malformed
  JSON failures. Backend timestamp cases verify positive/negative offsets, millisecond precision,
  missing/malformed offsets and invalid dates against explicit UTC expectations.

The old push component class mixed 21 pure URI/IP/options checks with DNS and HTTP sender tests.
Those 21 checks now live in the Unit class, matching the existing test-type definitions; their
expectations are preserved. Another **54 new unit cases** cover missing boundaries. DNS, connections,
authentication hosts, HTTP senders and SQL tests retain their corresponding types. No integration or
component execution is merged into the unit report, and no source is excluded to improve its score.

### Confirmed bug and provider regression

The malformed-point unit case initially reproduced `PlatformNotSupportedException` wrapping a
`CryptographicException` from Windows CNG's `ECDiffieHellman.Create(ECParameters)`. The existing
subscription validator caught format/crypto/argument errors but let that provider wrapper escape.
It now translates the wrapper to the same failed validation result. Real valid P-256 input remains
accepted; curve/encoding validation is not bypassed. The existing error-memory lesson was extended
to include this second affected crypto boundary.

`PushApiTests.InvalidCurvePointReturnsBadRequestWithoutPersistingASubscriptionOrBinding` exercises
the actual authenticated route and SQL-backed service with the malformed point. It asserts HTTP 400,
no auth-secret echo and unchanged subscription/binding counts. The authorized Docker SQL instance
uses the existing secure process-supplied credential, encrypted certificate-validated connection and
isolated fixture database. No shared data, services, certificates or trust settings were changed.

### Scope limits

The remaining 88 red unit entries include route/startup registration, identity/session flows,
delivery transports/workers and SQL mutations, plus private policy code reached through those
boundaries. A pure unit suite does not establish their runtime acceptance. Their proper component,
persistence and integration evidence remains separate. Making the unit-only artifact entirely green
would require broader execution, excluding uncovered code, misclassifying those suites or further
fragmenting cohesive methods solely for scores; none of those report changes was made here.

### Verification and artifacts

All **506** selected tests pass: **362 Unit**, **140 Component**, and **4 SQL Push API** cases.
The malformed-point test initially failed with the real Windows provider exception; its unchanged
false/HTTP-400 expectations pass after the validation fix. Failed evidence remains under
`Key-validation`, and focused earlier results remain under `Focused`.

Debug and Release solution builds report zero warnings/errors. Native `dotnet format
FieldEventManagement.slnx --verify-no-changes --no-restore`, changed Markdown formatting and
`git diff --check` pass. Commands use the existing native test runners, `.runsettings`, `TestType`
selectors, the scoped `FullyQualifiedName~PushApiTests` filter, TRX and pinned ReportGenerator.
No whole-provider, browser, deployment or manual delivery rerun is claimed.

The refreshed unit artifact is `Unit/report/index.html` in this pass's run directory. It uses only
fresh `TestType=Unit` coverage. Component and SQL push reports are generated separately under
`Component/report` and `Integration-push/report`; they are not merged into the unit artifact.
All 63 unit SVG files parse. Headless Edge rendered the policy class and method-metric table;
the screenshot was visually inspected and shows CRAP 6–8 for the formerly red pure policies.
The earlier requested report remains historical evidence. No changes were committed or staged.

## Component and Docker SQL execution — 5 December 2026

The user authorized executing the component and SQL-dependent paths left unmeasured by the unit-only
artifact. The working tree was clean. This pass changes no application code or tests; it records
fresh execution under `tests/TestResults/coverage/component-sql-execution-20261205/`.

### Actual results

| Debug suite                       | Passed | Failed / skipped | Application lines / branches |
| --------------------------------- | -----: | ---------------- | ---------------------------- |
| Unit                              |    362 | 0 / 0            | 30.6% / 35.7%                |
| Component                         |    140 | 0 / 0            | 39.0% / 38.5%                |
| Persistence                       |     19 | 0 / 0            | 10.6% / 5.5%                 |
| Compatibility                     |     14 | 0 / 0            | 0.0% / 0.0%                  |
| In-process SQL Integration        |    126 | 0 / 0            | 91.5% / 73.2%                |
| Combined union of the five groups |    661 | 0 / 0            | 96.0% / 88.8%                |

All **661** selected tests pass. The complete component suite exercises actual adapters, hosts,
authentication, controlled HTTP delivery and startup boundaries. The complete in-process Backend
SQL suite exercises actual provider transactions, replay, authorization, reads, migration/data
preservation, notification/push concurrency and worker recovery, including the malformed-point
HTTP 400/no-write regression. Compatibility probes execute no included application source, which
remains explicit in their zero application-coverage measurement.

The combined HTML reports **"No risk hotspots found."** Inspection of all 657 generated method rows
confirms maximum complexity **9** and maximum CRAP **16**. These are fresh same-run execution metrics,
with no source exclusions, threshold changes, test reclassification or percentages averaged together.
Unit-only coverage remains separate; component and SQL results do not replace its meaning.

### Execution boundaries and artifacts

`dotnet build FieldEventManagement.slnx --no-restore` passes with zero warnings/errors. Native
`dotnet test` ran the four local `TestType` selectors separately with `.runsettings`, TRX and individual
result directories. Backend SQL ran with
`TestType=Integration&FullyQualifiedName!~DeploymentTests` against the already healthy Docker SQL
instance on `127.0.0.1:14333`. Existing credentials stayed in the test process environment;
`Encrypt=True;TrustServerCertificate=False` remained enforced. Fixtures created/removed only their
unique databases. No services, certificates, shared storage or application data were changed.

The deployed Backend container was absent. Deployed endpoint/source-to-Backend checks, browser QA
and manual/external push delivery were not run; no deployment was performed to manufacture those
prerequisites. This does not limit the completed in-process component and SQL selections above.

Pinned ReportGenerator produced separate `Unit`, `Component`, `Persistence`, `Compatibility` and
`Integration-provider` HTML/SVG/JSON/Markdown reports and a `Combined/report/index.html` from their
explicit five same-run inputs. Historical inputs are not merged. All 377 generated SVGs parse.
Headless Edge rendered the combined summary, and its coverage/no-hotspot result was visually
inspected. Changed Markdown formatting and `git diff --check` pass. No changes were staged or
committed.

## Combined coverage gap tests — 5 December 2026

The user requested missing tests against the combined report. This pass adds **70 test cases** and
strengthens existing authorization, REST ingestion and push enrollment assertions. Application code,
test classifications, collector exclusions, risk thresholds and retry budgets are unchanged. The two
existing modified evidence documents were preserved and extended.

### Behavior exercised

- Agent persistence: synchronous version advancement and append-only enforcement; rejection of
  volatile storage and missing migrations; exhausted abandoned leases; retained receipts and audit
  outcomes after timeout, network, protocol and malformed stored-payload failures. Actual forwarding
  and cleanup workers recover from a controlled SQLite command failure and complete the original
  delivery or cleanup, preserving its receipt.
- Agent components: native registered REST/gRPC transports, protobuf request/receipt framing and
  bearer metadata; dependency/operator endpoints; health status, network/timeout and caller
  cancellation; invalid token lifetimes, cache-gate recovery and credential-origin restrictions.
  Native gRPC HTTP boundaries are controlled without substituting the production client or transport.
- Backend SQL: synchronous append-only audit protection; distinct health failures; request rejection
  without history/receipt/outbox writes; push transport/protected-data failures and interrupted
  leases; an ACK committed during eligibility that prevents sending; actual outbox retry and
  completion after repairing its audience; push re-enrollment and expiry between session resolution
  and enrollment; cross-subject revocation rejection; silent authorization and role probes; REST
  conflict/forbidden responses with unchanged persisted content; demo grant/Identity initialization
  failures that preserve existing records and do not disclose passwords.
- Backend components and contracts: registered disabled-push behavior, native DNS cancellation,
  production signing/encryption certificate registration with independently validated JWT output,
  undefined receipt dispositions, invalid fingerprints and unknown event triggers. Certificate files
  are generated for the test and removed; machine trust and production key configuration are untouched.

### Verified results

| Debug suite                |  Passed | Failed / skipped | Lines / branches  |
| -------------------------- | ------: | ---------------- | ----------------- |
| Unit                       |     373 | 0 / 0            | 33.6% / 36.6%     |
| Component                  |     158 | 0 / 0            | 40.1% / 39.2%     |
| Persistence                |      35 | 0 / 0            | 12.6% / 6.2%      |
| Compatibility              |      14 | 0 / 0            | 0.0% / 0.0%       |
| In-process SQL Integration |     151 | 0 / 0            | 93.0% / 74.3%     |
| Combined union             | **731** | **0 / 0**        | **99.3% / 91.2%** |

Combined covered lines increase from **3996/4160** to **4133/4160**; uncovered lines decrease from
**164 to 27**. The collector reports **1693/1856** covered branches in the final union. All **657**
method metric rows were inspected: maximum cyclomatic complexity remains **9**, maximum CRAP drops
from **16 to 10**, and ReportGenerator reports **"No risk hotspots found."** This is not a claim of
100% line or branch coverage. Percentages come directly from the native collector and ReportGenerator.

Debug/Release solution builds complete with zero warnings/errors. Native `dotnet format
FieldEventManagement.slnx --verify-no-changes --no-restore`, changed Markdown formatting and
`git diff --check` pass. Native `dotnet test` uses `.runsettings`, `TestType` selectors and TRX;
the Backend provider filter remains `TestType=Integration&FullyQualifiedName!~DeploymentTests`.
SQL uses the previously authorized Docker instance at `127.0.0.1:14333`, process-only credentials,
encrypted certificate-validated connections and uniquely owned fixture databases.

Initial focused failures are retained. Native gRPC fixture DNS interception required configuring
only the gRPC terminal handler; OpenIddict retains its required primary HTTP handler. The synchronous
SQL comment test now uses a real fixture user to satisfy the author foreign key. A new ownership
test initially used `ClaimsPrincipal.Clone()`, which shared its identity object; it now independently
clones the identities and asserts the original subject is unchanged. The unchanged security/state
assertions pass in the final complete suites; no application defect or relaxed expectation is claimed
for these test setup corrections.

### Artifacts and remaining limits

Fresh evidence is under `tests/TestResults/coverage/coverage-completion-20261205/`. The final explicit
five-input union uses only `Unit-final`, `Component-final`, `Persistence-final`, `Compatibility` and
`Integration-accepted`. Focused, failed and superseded measurements are retained separately and
excluded from the union. Pinned ReportGenerator generates each selected group's HTML/SVG/JSON and
`Combined/report/index.html`. All **378** SVGs in the six final reports parse. Headless Edge renders
the combined summary and its screenshot is visually inspected.

The remaining 27 uncovered lines include public push-provider socket connection/ownership paths;
the unresolved-duplicate rethrow and subscription uniqueness-race/session-revocation failure paths;
outbox shutdown cancellation; validation-protected enum/actor guards; and compiler/constructor or
closing-brace sequence points. Both transport retry-budget fall-through throws are unreachable with
the fixed two-attempt loop; the token-cache rethrow follows a cancellation check that already throws
when its catch filter is true. These are retained, not excluded or reached by weakening budgets,
authorization, SSRF checks or TLS. Browser QA, deployed endpoints and real/manual push delivery remain
unexecuted. No services or shared storage were reset, and no changes were staged or committed.

## Missing branch coverage — 5 December 2026

Added **78 cases** against partially covered decisions in the combined report: **30 Unit**, **23
Component**, and **25 SQL Integration**. Some initial additions were committed by the user during an
approval-review usage-limit interruption; execution resumed against that workspace. Concurrent client
and error-memory edits were preserved. This work changes tests and evidence records, with no
application behavior, collector filters, test classifications or risk thresholds changed.

### Added behavior checks

- Both compiled contract copies preserve absent, empty and populated protobuf text, reject missing
  identifiers/coordinate precision, and reject invalid receipt identities or dispositions.
- Domain tests prove rejected/no-op mutations leave revision, history, comments and state unchanged;
  filters enforce each owned text limit and select actual search/technician matches.
- Native authentication registration rejects individual issuer, credential, digest, uniqueness and
  rate-limit failures. Native token acquisition/cache tests verify renewal with both configured skew
  and a short token lifetime. Broker mapping rejects null/malformed bodies, and a successful native
  gRPC response with the wrong receipt identity cannot acknowledge delivery.
- Authenticated SQL HTTP tests exercise invalid pagination/search/status filters, each login input
  boundary, missing users, and sign-in that revokes its previous session. Push-store tests persist
  exhausted abandoned leases, terminal final-attempt retries and saturation of excessive provider
  retry delays without overflow or acknowledgement.
- Ingestion tests use native EF save interceptors to commit a real competing SQL winner after the
  initial duplicate read. Both matching replay and conflicting content resolve through a clean
  context, with one event/history and the original outbox work. A real unrelated outbox primary-key
  collision must roll back the new event and propagate the provider failure instead of returning an
  accepted receipt. Null payloads and invalid message identities also cannot write an event.

### Verified results and artifacts

| Debug suite                |  Passed | Failed / skipped | Lines / branches  |
| -------------------------- | ------: | ---------------- | ----------------- |
| Unit                       |     403 | 0 / 0            | 33.6% / 37.8%     |
| Component                  |     181 | 0 / 0            | 39.9% / 40.0%     |
| Persistence                |      35 | 0 / 0            | 12.6% / 6.2%      |
| Compatibility              |      14 | 0 / 0            | 0.0% / 0.0%       |
| In-process SQL Integration |     176 | 0 / 0            | 93.0% / 76.4%     |
| Combined union             | **809** | **0 / 0**        | **99.3% / 94.7%** |

Covered branches rise from **1693/1856 to 1759/1856**, leaving **97** uncovered. Line coverage is
**4133/4160**, with **27** uncovered lines. Inspection of all **657** method metric rows confirms
maximum complexity **9**, maximum CRAP **10**, and **"No risk hotspots found."** The first complete
measurement exposed inconsistent execution of the duplicate-resolution catch by an existing parallel
race test; the new controlled-commit tests now prove both resolution and rethrow paths deterministically.
Percentages were not averaged, and prior-run coverage was not merged into the final union.

Debug/Release builds complete with zero warnings/errors. Native `dotnet format
FieldEventManagement.slnx --verify-no-changes --no-restore`, changed Markdown formatting and
`git diff --check` pass. The native test runs use `.runsettings`, separate `TestType` selectors, TRX
and the unchanged provider selector `TestType=Integration&FullyQualifiedName!~DeploymentTests`.
Docker SQL remains at `127.0.0.1:14333`, with process-only credentials, validated TLS and isolated
fixture databases. No services, shared data, certificates or retry policies were changed.

Artifacts are under `tests/TestResults/coverage/branch-gaps-20261205/`. The final explicit union
uses only `Unit`, `Component`, `Persistence`, `Compatibility` and `Integration-final`; focused,
failed and superseded results are retained separately. Pinned ReportGenerator produces the final
`Combined/report/index.html` and separate type reports. All **378** SVGs in the six final reports
parse, and headless Edge renders the final summary for visual inspection.

Remaining uncovered branches include validation/middleware-protected fallbacks, absent HTTP feature
and principal variants, provider contention/failure paths, public push socket connections, and the
fixed retry loops' unreachable fall-through guards. This is **not 100% branch coverage**. Deployed
endpoint/browser/manual push execution is outside this run. No changes were staged or committed
by the agent.

## Further branch coverage — 5 December 2026

Added **20 cases**: four Unit, seven Component and nine SQL Integration. Existing request-read
assertions now verify dispatcher decision actions, unfiltered/event-filtered status queries and empty
actions for decided requests. The workspace was clean at the start. Application source, security
checks, coverage filters, test classifications and risk thresholds are unchanged.

New cases exercise both services' real diagnostic registration and exception handlers with/without
an active trace, verifying the response correlation ID and private-detail redaction. Request-limit
middleware handles absent/read-only host features without changing the downstream result or a locked
limit. EF tooling rejects blank SQL connections and negative retry budgets. Native push validation
rejects valid-but-mismatched VAPID keys; the sender rejects a protected private endpoint before reading
unreadable key material or sending HTTP, and DNS policy rejects it as well.

SQL-backed cases verify every missing enrollment-field branch and disabled push with no subscription
or binding writes. Principals missing an authorization ID or subject cannot resolve/revoke a real
session, whose persisted authorization and binding remain intact. Human authorization supports a
non-HTTP resource while still rejecting an expired session.

| Debug suite                |  Passed | Failed / skipped | Lines / branches  |
| -------------------------- | ------: | ---------------- | ----------------- |
| Unit                       |     407 | 0 / 0            | 33.6% / 37.9%     |
| Component                  |     188 | 0 / 0            | 40.9% / 41.6%     |
| Persistence                |      35 | 0 / 0            | 12.6% / 6.2%      |
| Compatibility              |      14 | 0 / 0            | 0.0% / 0.0%       |
| In-process SQL Integration |     185 | 0 / 0            | 93.0% / 77.1%     |
| Combined union             | **829** | **0 / 0**        | **99.3% / 95.9%** |

Covered branches increase from **1759/1856 to 1780/1856**, leaving **76** uncovered. Line coverage
remains **4133/4160**, with **27** uncovered lines. All **657** method metric rows were inspected:
maximum complexity **9**, maximum CRAP **10**, and **"No risk hotspots found."** These are native
collector/ReportGenerator results; percentages were not averaged or thresholds changed.

Debug/Release builds report zero warnings/errors. Native `dotnet format FieldEventManagement.slnx
--verify-no-changes --no-restore`, changed Markdown formatting and `git diff --check` pass. Native
`dotnet test` executes the full local `TestType` selectors and the unchanged Backend provider selector
`TestType=Integration&FullyQualifiedName!~DeploymentTests`, with `.runsettings`, coverage and TRX.
The authorized Docker SQL instance uses process-only credentials, certificate-validated encrypted
connections and isolated fixture databases. No shared data, services or machine trust were changed.

Artifacts are under `tests/TestResults/coverage/branch-expansion-20261205/`. The final explicit union
uses only `Unit-final`, `Component`, `Persistence`, `Compatibility` and `Integration-provider`.
Focused and superseded inputs are excluded. Pinned ReportGenerator produces per-type reports and
`Combined/report/index.html`; all **378** final SVGs parse. Headless Edge renders the combined summary
and its screenshot is visually inspected. This is not 100% branch coverage: protected fallback,
provider contention/failure, public socket and fixed retry-loop guard paths remain. Browser, deployed
endpoint and manual/external push execution are not claimed. No changes were staged or committed.

## Documentation ownership and current-source audit — 6 December 2026

### Scope and disposition

- Inventoried 53 first-party Markdown files and 97 SVGs, including hidden agent/skill/standards
  files and test-owned diagrams. Historical records were checked as dated records, not rewritten
  as assertions of current acceptance. Dependencies, generated build output and ignored artifacts
  were excluded from the maintained-document set.
- Moved the two private implementation plans, five offline SVGs/their gallery and two unimplemented
  Agent topology SVGs into ignored `plans/`. Preserved extracted alternative/offline/broker design
  text and editable Mermaid there. Current application documentation retains implemented behavior,
  technologies and operational limits; the working QA test plan remains tracked.
- Kept change history in `.github/changelog/`, findings/results in this record and admitted lessons
  in `.github/memory/errors.md`. Replaced unavailable private-plan references with the existing
  dated records. No historical test run was promoted into new runtime evidence.
- Corrected the Agent-database availability boundary, shared-SQL outage expectations, main-grid
  versus expanded-technician filtering instructions, SQLite usage in both POC hosts, local EF tool
  inventory, selected-field Agent schema names and guide/diagram ownership references.
- Refreshed indexes, incoming links and the current diagram count: 88 application/guidance SVGs
  plus two test-owned SVGs. There are 50 maintained Markdown files after relocating plan material.

### Verification and limits

- Cross-checked all 34 Backend table cards and five Agent SQLite POC table cards against checked-in
  EF snapshots: all mapped column names were represented. This is schema-source evidence, not a
  live SQL/SQLite migration or provider-constraint run.
- Rendered all 90 maintained SVGs with Edge/Playwright; inspected contact sheets and checked text
  bounds. Regenerated changed Mermaid figures with installed Mermaid CLI 12.2.0 and inspected them.
- The native `GeneratedGraphMatchesArchitectureTransitions` test passed (1/1); it compiles the
  projects and compares the documented lifecycle edges with the actual Stateless model.
- Application behavior and configuration were reviewed against host composition, endpoint policies,
  persistence/queue owners, client stores/routes/grid templates, dependency pins, Compose,
  service-worker/build configuration and standalone scripts. No application-code changes, service
  restarts, disruptive QA, real provider delivery or historical acceptance reruns were performed.
- Validated 865 local links/anchors across all 50 maintained Markdown files; all 90 SVGs passed
  XML/accessible-metadata and external-resource checks. All 50 current Mermaid blocks parsed and
  rendered with native CLI 12.2.0. Full-library Prettier and Git whitespace checks passed.
- Git ignore/index and standalone source-enumeration checks exclude the entire private `plans/`
  folder. Former tracked plan-only assets are staged as deletions; no commit or history rewrite
  was made. Disposable inventories and renders are in ignored
  `artifacts/documentation-audit/`; they are not application documentation or deployment artifacts.

### Open source finding: obsolete SQL-outage browser expectation

**Source-reviewed; not executed.** The `SQL outage` scenario in
[event-ingestion.spec.ts](../client/e2e/event-ingestion.spec.ts) stops the shared SQL container but
still expects Agent HTTP `202` and healthy readiness. The default Agent now uses a separate SQL
Server database on that same server, so new intake/readiness must fail safely while its store is
unavailable. Previously committed work must survive and resume after recovery. The test's current
expectation belongs to the retired SQLite-backed deployment assumption.

QA-16 now documents the SQL-backed behavior and explicitly marks the existing automation as
requiring a separate correction. This documentation audit did not weaken assertions or change test
code, and the stale scenario must not be reported as current default-stack outage evidence.

## Assignment rationale and offline bonus documentation — 6 December 2026

- Read the supplied Hebrew assignment's DOCX body without modifying the source document. It requires
  explicit architecture trade-offs, at least two Agent technology alternatives, and a high-level
  theoretical offline description covering local storage, synchronization and conflicts.
- Added three curated submission documents under `docs/proposed-and-future-work/`. Moved the two
  conceptual Agent alternative SVGs from private plans, retained editable Mermaid, and added a short
  offline stack/rationale/replay/conflict proposal with its own SVG. The offline prose is about 390
  words; it does not claim implementation or publish detailed execution checklists.
- Preserved current-runtime scope in the main architecture, with a stable link to the decision
  rationale. Updated the documentation index, diagram library and placement guidance to distinguish
  tracked assignment proposals from ignored detailed execution plans.
- Verified local links/anchors across 53 Markdown files and XML/metadata across 93 SVGs. Parsed and
  rendered all three proposal Mermaid sources with installed Mermaid CLI 12.2.0; rendered/inspected
  the three final proposal SVGs with Edge/Playwright and checked outer text bounds. Formatting and
  Git whitespace checks passed. Current-runtime gallery remains at 88 illustrations.
- This was a documentation change. No application code, schema, package pins or running services
  changed; no offline feature, provider acceptance or candidate human review was inferred from it.

## Assignment gap correction and SQL recovery — 6 December 2026

The user accepted descriptive setup/documentation filenames; no README stub is required for this
submission. Architecture rationale and the theoretical offline bonus remain documented rather than
being expanded into additional runtime features.

**Initial failures retained:** correcting QA-16 first exposed intake returning 500 during a real
SQL outage. EF's non-retrying execution strategy wrapped the provider exception. Recognizing that
wrapper exposed a second failure: a SqlClient pool timeout, reported as an untyped
`InvalidOperationException`, stopped a queue worker and the Agent host. Both runs restored SQL and
Backend in `finally`; the Agent was recreated with the subsequent fix.

**Implemented:** SQL connection failures are normalized through the EF connection-failed interceptor;
wrapped storage exceptions are recognized without making unrelated programming errors retryable.
QA-16 now holds Backend offline, commits a report to Agent storage, stops shared SQL, verifies new
intake/readiness return 503, restores SQL, checks the original receipt, starts Backend, verifies
delivery without duplication, and successfully retries the report rejected during the outage.

Verification used source revision `0ab2863` plus task changes, Windows 10.0.26300 / Edge
159.0.8154.6, trusted HTTPS client `4300`, Backend `5001` and Agent `5002`. Agent was rebuilt from
the changed source using `docker compose build agent` and recreated using
`docker compose up -d --no-deps agent`; Backend/client retained their existing demo images.
The final import-order correction has no behavior difference from the tested Agent image.

- `dotnet build FieldEventManagement.slnx -c Release --no-restore`: passed, zero warnings/errors.
- `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore`: passed after fixing
  import order.
- `dotnet test tests/FieldEventManagement.Agent.Tests -c Release --no-restore --filter
'FullyQualifiedName~DurableIngressEndpointTests|FullyQualifiedName~QueueStorageRecoveryTests'`:
  10 passed, including wrapped-failure forwarding/cleanup and no-receipt/retry endpoint regressions.
- `npm run lint --prefix client` and `npm run typecheck --prefix client`: passed.
- Native Playwright, config `client/playwright.config.ts`, one worker: `event-ingestion.spec.ts
--grep 'SQL outage'` passed; `event-ingestion.spec.ts notifications.spec.ts --grep
'external source reaches SQL|event notification destinations'` passed 2/2. Commands used Node's
  `--env-file=.env`, the trusted public CA through `NODE_EXTRA_CA_CERTS`, the URLs above and
  `--reporter=line`; authentication traces/screenshots/video remained disabled.

Ignored artifacts under `artifacts/assignment-review/` retain native failure context and run-status
files. Unique demo events/inbox/history fixtures remain because no safe deletion API exists;
no volumes or databases were reset. SQL, Backend and Agent were restored and verified running.
Actual Windows presentation/click after Edge fully exits remains a manual acceptance gate, not
missing notification implementation. The existing interactive case was not run without a human
observer; no provider/OS delivery claim is made by these checks.

## Scoped literal cleanup — 6 December 2026

- Consolidated Agent actor/error storage limits, including operator validation and queue leases;
  replaced the queue constraint's numeric status with `QueueStatus.Processing`. Named SQL page bytes,
  write-lock timeout and lock error number, using parameterized EF SQL for their values. The lock
  timeout remains a fixed internal budget for this POC; no new deployment configuration was added.
- Reused one source rate-limit policy identifier across registration and endpoint consumers.
  Authentication browser checks now require `FIELD_EVENTS_BACKEND_URL`; ingestion checks use
  generated `EventPriority.Normal` and scenario-owned wait budgets. Ordinary routes, protocol tokens,
  UI text, historical migrations and meaningful test inputs were retained.
- `dotnet build FieldEventManagement.slnx -c Release --no-restore` and
  `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` passed.
- Focused Agent tests passed 28/28 with filter
  `FullyQualifiedName~DurableIngressEndpointTests|FullyQualifiedName~QueueStorageRecoveryTests|FullyQualifiedName~AuthenticationConfiguration`.
  Real SQL tests passed 5/5 with filter `FullyQualifiedName~AgentSqlServerTests`, using the existing
  trusted local SQL instance and uniquely named fixture databases. These cover admission, locking,
  capacity measurement, leases, constraints and model drift; no migration was needed.
- `npm run lint --prefix client` and `npm run typecheck --prefix client` passed. Native Playwright
  with one worker and filter `Angular login|external source reaches SQL|OIDC client rejects` passed
  4/4 across `authentication.spec.ts` and `event-ingestion.spec.ts`. Trusted HTTPS, process-supplied
  credentials and disabled authentication traces were preserved. The browser checks used existing
  demo images; the changed Agent source was exercised by the .NET host/provider tests.
- Browser output directory: ignored `artifacts/literal-cleanup/browser`. One unique browser intake
  fixture remains in the demo store. No shared service outage or data reset was performed. One
  browser launch was initially blocked by an approval-review usage limit, then passed when resumed.

## Test reports — 6 December 2026, run 20261206-155059

Measured revision `3414fa0` plus the scoped literal-cleanup working tree, using existing Release
test assemblies, `.runsettings`, Microsoft Code Coverage, native Angular/Vitest coverage and pinned
ReportGenerator 5.6.2. Raw TRX/Cobertura and generated HTML/SVG/Markdown/JSON are retained locally
under `tests/TestResults/coverage/20261206-155059/`; Angular raw coverage remains under
`client/coverage/field-event-management-client/`.

| Suite                              | Passed | Failed | Skipped | Line coverage | Branch coverage |
| ---------------------------------- | -----: | -----: | ------: | ------------: | --------------: |
| Unit                               |    420 |      0 |       0 |         12.5% |           28.2% |
| Component                          |    194 |      0 |       0 |         16.2% |           33.6% |
| Persistence                        |     42 |      0 |       0 |         74.2% |           44.3% |
| Compatibility                      |     14 |      0 |       0 |            0% |              0% |
| Integration, corrected environment |    210 |      0 |       0 |         41.9% |           59.9% |
| Combined .NET                      |    880 |      0 |       0 |         98.3% |           95.6% |
| Angular                            |    115 |      0 |       0 |        90.19% |           83.3% |

Each .NET type ran with `dotnet test FieldEventManagement.slnx -c Release --no-build --settings
.runsettings --filter TestType=<type> --logger trx --results-directory <run/type>`. Reports used
the testing guide's ReportGenerator formats and explicit same-run Cobertura paths. Combined .NET
merges only the five successful type reports; it does not average percentages. Angular ran with
`npm test --prefix client`, then its LCOV was rendered separately. Angular's native summary rounds
lines to 90.19%; ReportGenerator displays 90.1% for the same 993/1101 covered lines.

The initial Integration selection in `Integration/` passed all 200 Backend tests and six Agent
tests but failed four Agent tests because the supplied issuer setting was absent. No assertions or
application code changed. The corrected full run in `Integration-retry/` passed 210/210 with the
actual public issuer and existing demo machine credentials. The failed run is retained and excluded
from the successful coverage report. SQL connections preserved encryption/certificate validation;
fixtures created/removed only their uniquely named databases. Shared services were not stopped.

Coverage limits: the current .NET collector includes four provider-specific generated migration or
snapshot classes, so these percentages include that generated code. Compatibility tests intentionally
probe dependencies and show no application coverage. Angular bootstrap/routes and unexercised failure
branches remain in the denominator. No browser suite or physical Windows notification acceptance was
performed in this report run; earlier browser evidence remains separate. Full repeat-run commands
and report paths are owned by [the testing guide](../tests/TESTING_GUIDE.md).

## Green complexity and CRAP report — 6 December 2026

Run directory: `tests/TestResults/coverage/green-risk-20261206/`. Baseline was the preceding
`20261206-155059/Combined` report. Source changes were incorporated into revision `8b9daf9` during
the session; verification includes the final working-tree adjustment retaining scoped dispatcher
resolution inside the send-error boundary. No agent commit or staging command was issued.

### Changes and measured methods

| Owner / method                      | Previous complexity | Current complexity |
| ----------------------------------- | ------------------: | -----------------: |
| Agent `AgentStorage.IsUnavailable`  |                  16 |                  6 |
| New database-failure predicate      |                   — |                  8 |
| Backend `OutboxWorker.ExecuteAsync` |                  16 |                  4 |
| Outbox dispatch orchestration       |                   — |                  8 |
| Outbox send/error handling          |                   — |                  1 |
| Outbox attempt/ACK recording        |                   — |                  4 |

Storage classification separates database failures from wrapped and file-I/O failures, preserving
the recognized types and unrelated-programming-error behavior. Outbox polling, bounded sending and
durable attempt recording now have cohesive owners in the same worker. The original DI scope spans
the entire attempt; dispatcher resolution remains inside the same error boundary as sending.
Shutdown cancellation propagates, ACK eligibility retains its original short-circuit predicates,
and the recorded flag, telemetry, retries and lease-fencing decisions are unchanged.

The baseline's largest complexity values (up to 138) came from generated provider-specific EF
migrations and snapshots. `.runsettings` already excluded the standard `Migrations` directory but
missed `SqliteMigrations` and `SqlServerMigrations`. The collector now applies that existing
generated-code policy to all three names. Historical migrations were not edited, and provider
tests still execute and verify their schemas. No hand-written application source or uncovered
application branch was removed; report thresholds were not changed. Percentages from the two
different generated-code denominators must not be presented as a pure testing improvement.

### Verification and report

Release solution build passed with zero warnings/errors; native .NET format verification passed.
Fresh native xUnit/Cobertura runs passed Unit 420, Component 194, Persistence 42, Compatibility 14
and Integration 210: **880 passed, zero failures/skips**. Existing regressions exercise wrapped
storage rejection/recovery, no-receipt-on-failure, retained queued work, worker retry exhaustion,
outbox delivery, ACK/fallback, leases and cancellation. Real SQL used existing trusted TLS and
uniquely named fixture databases; no shared service interruption or volume reset was performed.

Pinned ReportGenerator 5.6.2 generated per-type and Combined HTML/SVG/Markdown/JSON reports from
explicit successful inputs under this single run directory. The combined report states
**No risk hotspots found**, with maximum displayed **complexity 12 / CRAP 20** across 712 displayed
method metric rows. This is green at the unchanged tool thresholds, not a claim that every method
is below ten. Agent classification/worker methods changed here measure at most eight.

Combined hand-written application line coverage is 97.8%, branch coverage 94.5%. The highest remaining
CRAP values are 20 for uninstrumented standalone-hosting entry methods; they remain in the measured
source. Type-specific reports can still flag work owned by other suites; the green claim applies
to the combined suite. No Angular or browser tests were rerun for these server-only changes, and
no browser/OS push-delivery claim is inferred from the metrics.

## Updated Windows standalone distribution — 6 December 2026

- Built current Backend and Agent as self-contained `win-x64` Release executables and Angular with
  `production,standalone` using `powershell.exe -ExecutionPolicy RemoteSigned -File
scripts/Build-Standalone.ps1`. The recipient still needs no .NET/Node/Docker/SQL Server install.
- Added Git-eligible `releases/windows/Helmas-POC-win-x64-latest.zip`, `SHA256SUMS.txt` and a short
  installation guide. Successful builds update the latest copy and verify its hash against the
  timestamped artifact. Binary attributes preserve ZIP bytes; a local ignore file excludes extracted
  installations. No files were staged, committed or uploaded by the agent.
- Final timestamped package: `artifacts/standalone/Helmas-POC-2026-12-06/Helmas-POC-win-x64-20261206-162943.zip`.
  Its file manifest verifies 1,673 payload files; the archive additionally includes that manifest.
  The source snapshot preserves the new release guide, excludes the distribution ZIP/checksum and
  contains no local plans, initialized databases, private keys or local secret configuration. Tracked
  source configuration templates remain intentionally included.
- Extracted the first build into `artifacts/standalone-smoke/20261206-162405/`. Windows PowerShell
  setup ran with `-SkipCertificateTrust`; only that ignored test copy was configured with the existing
  trusted development certificate. `Start.ps1 -NoBrowser` started both hosts and migrated fresh
  independent SQLite databases. The existing browser intake case passed against client/Backend
  `https://localhost:5501` and Agent `https://localhost:5502`, using generated test-copy credentials:
  login, live grid, history, inbox, identical retry receipt and changed-payload conflict all passed.
  Despite the reused case's SQL wording, this test used SQLite, not SQL Server.
- The final rebuild corrected source-document inclusion. Its Backend/Agent/client payload matches
  the smoke-tested publish, apart from Angular's service-worker manifest build timestamp; all other
  manifest content matches. The final runtime code therefore matches the exercised package.
- `Stop.ps1` stopped only the test copy's processes; ports 5501/5502 were released and committed
  SQLite data retained in the ignored smoke directory. Removed the two task-generated personal-store
  certificates by their exact PFX-derived thumbprints; trusted roots were not changed. The shipped
  ZIP remains uninitialized. First-recipient certificate-trust UI and a different physical Windows
  machine were not tested. Builder syntax, Markdown formatting and Git whitespace checks passed.
