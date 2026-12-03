# .NET standards

Apply [clean-code standards](clean-code-standards.md). Framework versions, persistence choices and
service topology belong to the application's design; use only APIs supported by the pinned SDK and
installed dependencies.

## Native tooling, types and configuration

- Prefer SDK conventions: project files, `Directory.Build.props`, `Directory.Packages.props`,
  `.editorconfig`, `appsettings.{Environment}.json` and standard MSBuild items. Use ordinary xUnit
  facts/theories, traits, fixtures and VSTest `.runsettings` rather than custom attributes, enable
  flags, probe runners or linked test-source trees. Copy required public test assets into test
  output through MSBuild; never search ancestor directories for a repository root. Retain custom
  infrastructure only for a concrete unmet need.
- Enable nullable reference analysis and appropriate analyzers. Treat warnings as errors for owned
  code; fix causes rather than hiding diagnostics.
- Use truthful nullable types and narrow cohesive classes. Use records/classes for domain entities
  and durable contracts; avoid interface-per-class, generic repositories and custom unit-of-work
  wrappers without a concrete need.
- Keep transport DTOs distinct from persistence entities. Validate required fields, ranges, enum
  membership and unknown values at untrusted boundaries. C# `required` and enum deserialization do
  not establish runtime validity.
- Bind related deployment values to feature-scoped typed options and validate required settings at
  startup. Keep secrets outside committed configuration.

## Lifetimes, concurrency and persistence

- Keep I/O asynchronous through its call chain and propagate cancellation where supported. Avoid
  `.Result`, `.Wait()`, `async void`, unobserved tasks, unbounded parallelism and `Task.Run`
  wrappers around network/database calls. Respect provider limitations instead of disguising
  synchronous work.
- Scope mutable persistence contexts to an operation. Never use one EF Core DbContext concurrently.
  Dispose owned scopes/resources and use managed HTTP client lifetimes instead of repeatedly
  constructing clients.
- Keep transactions short and free of network calls. Enforce uniqueness and concurrency in the
  database. Coordinate explicit transactions with provider retry strategies and define recovery for
  uncertain commit outcomes.
- Project bounded read models; use no-tracking EF queries where appropriate. Real relational
  behavior requires provider integration tests, not EF InMemory.
- Use UTC for durable timestamps, monotonic time for elapsed durations, and injected `TimeProvider`
  when time affects behavior or deterministic tests.
- Own background work through tracked tasks/hosted services with bounded queues and concurrency.
  Cancel and await owned tasks before disposing resources; leave interrupted durable work
  recoverable and never acknowledge prematurely.
- Use asynchronous coordination for awaited work and suitable locks/atomic operations for
  synchronous shared state. Do not await under a synchronous lock.

## Errors, migrations and contracts

- Use structured logs and correlation IDs without secrets/private payloads. Handle exceptions at
  their owning boundary and return consistent ProblemDetails for HTTP failures. Prefer typed results
  when implementing Minimal APIs.
- Version and review migrations. Preserve existing data and document upgrades; do not mix
  `EnsureCreated` with migrations for the same database or reset storage to hide a migration
  failure.
- Scaffold migrations with the pinned `dotnet ef` tool. Keep framework-generated `.Designer.cs`
  metadata and model snapshots under source control; do not hand-maintain them or customize the
  generator to remove its standard directives. EF Core 10.0.15 itself emits paired
  `#pragma warning disable/restore 612, 618` around generated model code. These suppress
  obsolete-member warnings only in that generated scope; preserve them, without copying suppressions
  into owned application code or weakening project diagnostics. See Microsoft's
  [generator source](https://github.com/dotnet/efcore/blob/v10.0.15/src/EFCore.Design/Migrations/Design/CSharpMigrationsGenerator.cs#L192).
  Review/test generated `Up`/`Down` operations before applying. Preserve applied migration history
  and express subsequent schema corrections in a new migration. Use
  `dotnet ef migrations has-pending-model-changes` for each context to detect omitted model changes;
  checking applied migration history alone cannot do this. Follow Microsoft's
  [migration management](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/managing)
  and
  [deployment guidance](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying):
  explicit local/demo startup migration is a documented tradeoff; production deployment uses
  reviewed SQL or a migration bundle with a separate schema identity.
- Verify actual emitted serialization/HTTP contracts. Use source generation, specialized collections
  and other optimizations when a concrete need warrants it.
- Keep finite classifications numeric end to end. Declare enums with explicit values, persist them
  as integer columns with range check constraints, and expose enum members from read models, SignalR
  messages and query parameters instead of `.ToString()`-ing them into strings. ASP.NET Core
  describes a numeric enum as a bare `integer` schema, so register the repository's
  `OpenApiEnumSchemaTransformer` (or an equivalent supported extension) to publish `enum` values
  with `x-enum-varnames`; without that metadata the pinned generator can only emit untyped numbers
  or `NUMBER_1` members. Regenerate the client with the pinned tooling and never hand-edit generated
  output; prove the contract with the exported host document and a real consumer build.
- When the database itself must produce display text, for example reporting or ad-hoc joins, model
  the classification as a seeded type table keyed by the enum value with a restricted foreign key
  from the fact rows instead of a range check constraint. Seed the rows from the enum
  (`Enum.GetValues` through `HasData`) so the stored vocabulary cannot drift from the code, order
  creation/seed before adding keys in the migration, and keep the checks that encode business rules
  beyond membership, such as assignment or lease consistency.
- When a column changes representation, for example an enum previously stored as text, convert
  existing values inside the same reviewed migration in both `Up` and `Down` so no row is silently
  lost or fails conversion. Prove the upgrade path with a test that migrates legacy rows through the
  actual provider.

## Enforced Roslyn checks

[`Directory.Build.props`](../../../Directory.Build.props) enables the SDK's Roslyn analyzers at
`latest-recommended`, build/live analysis, code-style checks and warnings-as-errors. The SDK version
remains pinned. Additional diagnostic severity/style ownership is in
[`.editorconfig`](../../../.editorconfig), including disposal, cancellation forwarding, exception
rethrow and weak-cryptography checks. Fix violations in their owner; do not add suppressions to make
a build pass.

Run `dotnet build FieldEventManagement.slnx -c Release`,
`dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` and the relevant test
suite. CI runs these standard commands; Roslyn analysis is part of each project build, with no
auxiliary lint runner or test-code generation. Use SDK-shipped analyzers rather than adding a
redundant analyzer package without a concrete need.

## Following an operation through the host

[![Trace a .NET host operation](../../../docs/diagrams/guidance/dotnet-operation.svg)](../../../docs/diagrams/guidance/dotnet-operation.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Input[HTTP, message or scheduled work] --> Boundary[Authenticate and validate input]
    Boundary --> Scope[Create operation scope]
    Scope --> Policy[Check resource access and business policy]
    Policy --> Persist[Short provider transaction]
    Persist --> Result[Committed result or durable work intent]
    Result --> External[External I/O outside the transaction]
```

</details>

| Concern                | Owner                                | Review question                                                 |
| ---------------------- | ------------------------------------ | --------------------------------------------------------------- |
| Request representation | Transport DTO / validator            | Are unknown enums, nulls and size/range violations rejected?    |
| Business invariant     | Domain or application policy         | Can another entry point bypass it?                              |
| Resource authorization | Application boundary                 | Is current ownership rechecked before the mutation?             |
| Persistence lifetime   | Operation scope                      | Can two tasks use the same context concurrently?                |
| Retry                  | Narrow delivery/provider owner       | Can retries multiply or repeat non-idempotent effects?          |
| Error translation      | Responsible API/worker boundary      | Are failure categories stable without exposing private details? |
| Operator setting       | Typed options and startup validation | Are units, bounds and related settings validated?               |

### Durable mutation and uncertain outcomes

[![Durable mutation and uncertain outcomes](../../../docs/diagrams/guidance/durable-mutation.svg)](../../../docs/diagrams/guidance/durable-mutation.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant Caller
    participant Service
    participant DB as Relational database
    Caller->>Service: Stable operation identity and expected version
    Service->>DB: Check current access and prior result
    alt Existing matching result
        DB-->>Service: Stored safe result
    else New operation
        Service->>DB: Begin provider-managed transaction
        Service->>DB: Apply invariant and concurrency checks
        Service->>DB: Persist state, receipt and durable external-work intent
        Service->>DB: Commit
    end
    Service-->>Caller: Result
    Note over Caller,DB: Lost response requires resolving the original operation, not a new identity
```

</details>

This is a review model for operations that need durable replay, not a requirement to add
receipts/outboxes to every endpoint. Use the application's documented contract. A retry strategy
must encompass the correct transaction unit. Allocate stable IDs before retry, and reconcile an
ambiguous commit before repeating external effects.

### Verification by failure mechanism

| Change                                       | Appropriate evidence                                                       |
| -------------------------------------------- | -------------------------------------------------------------------------- |
| Pure transition or validation rule           | Domain/validator tests, including rejected inputs                          |
| EF query, index, FK, migration or rowversion | Tests against the actual relational provider                               |
| Serialization or OpenAPI                     | Emitted host contract and real consumer compilation                        |
| Cancellation or lease recovery               | Interrupted/expired work remains recoverable; stale completion is rejected |
| Authentication or TLS routing                | Real middleware and network trust checks at the affected boundary          |

`.runsettings` is VSTest's supported XML settings file. Use it for test execution settings and
non-secret endpoints; use process environment/secure stores for credentials. It is not an
application configuration loader or a custom test runner.

## Official documentation and best-practice references

Read the relevant topic before introducing or changing its behavior. Microsoft Learn may default to
a newer framework release: select the version matching the pinned SDK/runtime and verify package
APIs locally. These references support the standards; they do not authorize framework upgrades or
additional architecture.

| Topic                                       | Official reference / when to use                                                                                                                                                             |
| ------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| C# readability and consistency              | [Common C# code conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions): naming, layout and clear language usage                          |
| ASP.NET Core performance and reliability    | [ASP.NET Core best practices](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/best-practices): blocking calls, hot paths, allocations and bounded data access                     |
| Dependency injection and resource ownership | [Dependency injection guidelines](https://learn.microsoft.com/en-us/dotnet/core/extensions/dependency-injection-guidelines): service lifetimes, disposal and scope boundaries                |
| Typed configuration                         | [Options pattern](https://learn.microsoft.com/en-us/dotnet/core/extensions/options): binding, validation and startup checks                                                                  |
| Exceptions and recovery                     | [Best practices for exceptions](https://learn.microsoft.com/en-us/dotnet/standard/exceptions/best-practices-for-exceptions): appropriate handling, cleanup and preserving diagnostic context |
| Security                                    | [ASP.NET Core security topics](https://learn.microsoft.com/en-us/aspnet/core/security/): authentication, authorization, data protection and transport security                               |
| Efficient persistence reads                 | [EF Core efficient querying](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying): indexes, projections, bounded results and loading strategies                         |
| Database retry correctness                  | [EF Core connection resiliency](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency): execution strategies, explicit transactions and uncertain commits            |
| Maintainable unit tests                     | [Unit testing best practices](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-best-practices): readable, isolated and resilient behavioral tests                          |
| Test configuration                          | [VSTest runsettings](https://learn.microsoft.com/en-us/visualstudio/test/configure-unit-tests-by-using-a-dot-runsettings-file): standard endpoint/environment settings                       |
| Test lifetimes                              | [xUnit shared context](https://xunit.net/docs/shared-context): constructor cleanup and class/collection fixtures                                                                             |
| Automated code quality                      | [.NET code analysis](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/overview): compiler/platform analyzers and diagnostic configuration                                 |
| Analyzer enforcement                        | [Code analysis configuration](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/configuration-options): analysis modes and per-rule severity                               |

When dependencies change, recheck version-specific recommendations against the pinned SDK and
packages. Official samples explain supported APIs; local checks establish whether an integration
works in this repository.
