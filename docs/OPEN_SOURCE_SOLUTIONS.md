# Open-source solutions guide

This guide inventories the open-source solutions used by the .NET server and the Angular client,
explains how each one is used in this repository, and records why it was chosen. Overall system
design and decision records live in [docs/ARCHITECTURE.md](ARCHITECTURE.md); setup and operation
commands live in [docs/APPLICATION_SETUP.md](APPLICATION_SETUP.md). This guide owns only the
third-party component inventory. When a solution is added, replaced or removed, update its pin and
this guide in the same change.

## Solution map

[![Open-source solutions map](diagrams/guidance/open-source-solutions.svg)](diagrams/guidance/open-source-solutions.svg)

The map above groups every third-party component into four areas and draws only the relationships
that carry ownership meaning. Amber marks shared contracts, blue marks client components, green
marks server components, and violet marks version pins and tooling.

**How to read it, layer by layer:**

- **Version pins — one owner each** (top left). Each pin file is the single place where versions
  are declared: `Directory.Packages.props` for NuGet, `client/package.json` for npm, and
  `global.json` plus the Compose files for the SDK and container images. The dashed arrows mean
  "this file pins versions for that side" — they are configuration relationships, not runtime
  dependencies, which is why they are drawn dashed while everything else is solid.
- **Shared contracts — one definition per shape** (top right). `backend-openapi.json` is the REST
  snapshot; running `npm run generate:api` feeds it to the OpenAPI Generator, which emits the
  Angular client that the application code imports. `ingestion.proto` is compiled by `Grpc.Tools`
  into shared C# stubs used by both server processes. Neither side hand-writes DTO or message
  classes, so a contract change has exactly one author and one regeneration step.
- **Angular client** (middle). The generated API client lands in the Angular core/router layer;
  Material plus the Bootstrap grid and AG Grid build the UI; `angular-oauth2-oidc` performs the
  OIDC code flow against the server; the SignalR JavaScript client receives live hub messages; and
  the service worker hosts both the app shell and the Web Push subscription that receives encrypted
  pushes from the server. The violet box is the client's build/lint/test toolchain (Angular CLI,
  ESLint, Prettier, Vitest, Playwright).
- **ASP.NET Core server — Backend and Agent** (bottom). Carter modules and FluentValidation guard
  the admission boundaries; OpenIddict plus Identity issue and validate tokens for both human
  sign-in and the Agent's machine credentials; EF Core owns SQL Server truth and the Agent's SQL Server
  queue; Stateless defines the event lifecycle; and the transport box covers gRPC ingestion, the
  SignalR hub and the Web Push sender. The violet box is the server test stack (xUnit,
  Mvc.Testing, ReportGenerator).
- **The three solid runtime flows** between the sides are the OIDC code flow (client auth), live
  hub messages (server-to-client invalidations and notices) and encrypted Web Push (server to the
  service worker).
- **Eclipse Mosquitto and RabbitMQ do not appear** because they exist only in the `future-brokers`
  Compose profile; they are reserved options, not dependencies of the current flow.

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    subgraph pins["Version pins — one owner each"]
        p1["Directory.Packages.props<br/>NuGet versions"]
        p2["client/package.json<br/>exact npm versions"]
        p3["global.json and compose files<br/>SDK and images"]
    end

    subgraph contracts["Shared contracts — one definition per shape"]
        openapi["backend-openapi.json<br/>REST snapshot"]
        gen["OpenAPI Generator<br/>network disabled, digest pinned"]
        proto["ingestion.proto<br/>gRPC contract"]
        openapi -->|"npm run generate:api"| gen
    end

    subgraph client["Angular client"]
        ccore["Angular core,<br/>signal forms, router"]
        cui["Material, Bootstrap grid,<br/>AG Grid"]
        cauth["angular-oauth2-oidc"]
        creal["SignalR JavaScript client"]
        cpwa["Service worker:<br/>app shell and Web Push"]
        ctool["Angular CLI, ESLint,<br/>Prettier, Vitest, Playwright"]
        gen -->|"generated API client"| ccore
    end

    subgraph server["ASP.NET Core server — Backend and Agent"]
        sendpoints["Carter modules,<br/>FluentValidation boundaries"]
        sauth["OpenIddict and Identity:<br/>human and machine"]
        spersist["EF Core: SQL Server truth,<br/>Agent queue"]
        sflow["Stateless event lifecycle"]
        stransport["gRPC ingestion, SignalR hub,<br/>Web Push sender"]
        stest["xUnit, Mvc.Testing,<br/>ReportGenerator"]
        proto -->|"Grpc.Tools shared stubs"| stransport
    end

    cauth -->|"OIDC code flow"| sauth
    creal <-->|"live hub messages"| stransport
    stransport -->|"encrypted Web Push"| cpwa
    p1 -.-> server
    p2 -.-> client
    p3 -.-> server
    p3 -.-> client

    classDef contract fill:#fef3c7,stroke:#b45309,color:#451a03
    classDef app fill:#dbeafe,stroke:#2563eb,color:#172554
    classDef server fill:#dcfce7,stroke:#16a34a,color:#14532d
    classDef tool fill:#ede9fe,stroke:#7c3aed,color:#2e1065
    class openapi,proto,gen contract
    class ccore,cui,cauth,creal,cpwa app
    class sendpoints,sauth,spersist,sflow,stransport server
    class ctool,stest,p1,p2,p3 tool
```

</details>

## Version pinning

| Where                                                     | What is pinned                                                                                       |
| --------------------------------------------------------- | ---------------------------------------------------------------------------------------------------- |
| [Directory.Packages.props](../Directory.Packages.props)   | Every .NET NuGet package version through central package management                                  |
| [global.json](../global.json)                             | .NET SDK 10.0.404 (patch roll-forward only, no prereleases)                                          |
| [.config/dotnet-tools.json](../.config/dotnet-tools.json) | Repository-local EF migration tool version                                                           |
| [tests/dotnet-tools.json](../tests/dotnet-tools.json)     | The ReportGenerator global tool used for coverage rendering                                          |
| [client/package.json](../client/package.json)             | Exact npm versions (no version ranges), the Node/npm engine range and the pinned npm package manager |
| [compose.yaml](../compose.yaml)                           | Container image tags for SQL Server, the .NET runtime and the optional future brokers                |
| [compose.openapi.yaml](../compose.openapi.yaml)           | The OpenAPI Generator image, pinned by tag and digest                                                |

Upgrades check the pinned package APIs against the installed framework's official documentation
before any code change, then update the pin and this inventory together.

## Server (.NET)

Both `FieldEventManagement.Backend` and `FieldEventManagement.Agent` are ASP.NET Core applications;
the solutions below are grouped by the responsibility they serve.

### API surface and validation

| Solution                     | How it is used here                                                                                                                                                                                                                                                                                           | Why it is used                                                                                                                                                           |
| ---------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Carter                       | Feature endpoints are `ICarterModule` classes (for example [WorkflowEndpoints.cs](../server/FieldEventManagement.Backend/Features/Workflow/WorkflowEndpoints.cs)) registered through `MapCarter()` in both `Program.cs` files                                                                                 | Keeps minimal-API routes organized per feature without introducing MVC controllers or a hand-rolled route aggregator                                                     |
| FluentValidation             | `AbstractValidator<T>` rule sets run at process boundaries: workflow commands in [EventCommand.cs](../server/FieldEventManagement.Backend/Features/Workflow/EventCommand.cs), ingestion payloads in [EventPayloadValidator.cs](../server/contracts/EventPayloadValidator.cs) and broker messages in the Agent | One declarative rule definition per command/payload that both server processes apply at their admission boundaries                                                       |
| Microsoft.AspNetCore.OpenApi | `AddOpenApi()`/`MapOpenApi()` serve `/openapi/v1.json`; the snapshot [backend-openapi.json](../server/contracts/backend-openapi.json) is checked in and drives the generated Angular client                                                                                                                   | Gives REST one canonical contract owner so server schemas and the client SDK cannot drift independently (see [ANGULAR_DEVELOPMENT.md](../client/ANGULAR_DEVELOPMENT.md)) |

### Identity and authorization

| Solution                                            | How it is used here                                                                                                                                                                                                                                                                                                                                                                                                                                   | Why it is used                                                                                                                                                      |
| --------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| OpenIddict                                          | The Backend hosts an OAuth2/OIDC server with token, authorization and end-session endpoints passthrough plus local token validation ([AuthenticationRegistration.cs](../server/FieldEventManagement.Backend/Authentication/AuthenticationRegistration.cs)); the Agent is a confidential OIDC client for machine tokens ([AgentAuthenticationRegistration.cs](../server/FieldEventManagement.Agent/Authentication/AgentAuthenticationRegistration.cs)) | Standards-compliant identity hosted inside the repository, with no external identity provider, and one library covering both the server and the machine-client side |
| ASP.NET Core Identity (EntityFrameworkCore package) | `AddIdentityCore<AppUser>` with roles and EF-backed stores in the Backend                                                                                                                                                                                                                                                                                                                                                                             | Provides user, role and sign-in persistence that plugs into the OpenIddict server instead of maintaining custom credential storage                                  |

### Persistence

| Solution                          | How it is used here                                                                                                                                                                                                              | Why it is used                                                                                      |
| --------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------- |
| Entity Framework Core (SqlServer) | [Backend storage](../server/FieldEventManagement.Backend/Persistence/BackendStorage.cs) and [Agent storage](../server/FieldEventManagement.Agent/Persistence/AgentStorage.cs), independent SQL databases and migration histories | Migrations, concurrency and relational query mapping for the business store and durable Agent queue |
| Entity Framework Core (Sqlite)    | Standalone POC [Backend storage](../server/FieldEventManagement.Backend/Persistence/BackendStorage.cs), [Agent storage](../server/FieldEventManagement.Agent/Persistence/AgentStorage.cs) and test databases                     | Gives the standalone POC independent file-based stores with no SQL Server dependency                |
| Entity Framework Core (Design)    | Migration scaffolding only (`PrivateAssets="all"`)                                                                                                                                                                               | Developer-time tooling that must not become a runtime dependency of the published applications      |

### Workflow

| Solution  | How it is used here                                                                                                                                                                                                                   | Why it is used                                                                                                                                    |
| --------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------- |
| Stateless | [EventStateMachine.cs](../server/FieldEventManagement.Backend/Domain/Events/EventStateMachine.cs) defines the event lifecycle as states, triggers and permitted transitions, and `Mermaid()` renders the same definition as a diagram | An explicit, testable transition table is the single source for both runtime enforcement and the documented lifecycle, so the two cannot disagree |

### Transport and contracts

| Solution                                                                  | How it is used here                                                                                                                                                                                                            | Why it is used                                                                                               |
| ------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------ |
| gRPC (`Grpc.AspNetCore`, `Grpc.Net.ClientFactory`, health-check packages) | The Backend exposes `IngestionGrpcService`; the Agent registers a typed `IngestionClient` plus a health client ([DurableQueueRegistration.cs](../server/FieldEventManagement.Agent/Configuration/DurableQueueRegistration.cs)) | Typed, contract-first binary delivery for machine ingestion with generated stubs and standard health probing |
| `Grpc.Tools` + Google.Protobuf                                            | [ingestion.proto](../server/contracts/ingestion.proto) is compiled into shared C# for both processes (`PrivateAssets="all"` on the tooling package)                                                                            | The protobuf file owns the ingestion contract once; neither side hand-writes message classes                 |

### Observability

Both server projects pin these packages to 1.21.0 in
[Directory.Packages.props](../Directory.Packages.props).

| Solution                                                                            | How it is used here                                                      | Why it is used                                                |
| ----------------------------------------------------------------------------------- | ------------------------------------------------------------------------ | ------------------------------------------------------------- |
| `OpenTelemetry.Extensions.Hosting`                                                  | Host lifecycle, resource identity and tracing/metrics/logging providers  | Standard SDK integration without a shared hosting abstraction |
| `OpenTelemetry.Instrumentation.AspNetCore` and `OpenTelemetry.Instrumentation.Http` | Inbound HTTP and outbound HttpClient spans/metrics                       | Framework instrumentation and W3C propagation                 |
| `OpenTelemetry.Exporter.Console`                                                    | Development spans and metrics                                            | Local inspection without a collector                          |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol`                                      | Traces, metrics and scoped logs when the standard endpoint is configured | Optional export to an existing observability backend          |

Domain counters, duration histograms and backlog gauges use `System.Diagnostics` APIs.
See [configuration and signal names](APPLICATION_SETUP.md#opentelemetry-basic-poc).

### Realtime and notifications

| Solution                                | How it is used here                                                                                                                                                                                           | Why it is used                                                                                                                    |
| --------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
| SignalR (ASP.NET Core shared framework) | `AddSignalR()` and `MapHub<EventHub>()` with authorization in the Backend; the client uses the official JavaScript client                                                                                     | A negotiated, authenticated connection for live event updates, with reconnect handling provided by the framework                  |
| Lib.Net.Http.WebPush                    | [PushSender.cs](../server/FieldEventManagement.Backend/Features/Push/PushSender.cs) builds VAPID authentication, sends the payload and maps provider status codes to accepted/expired/retry/rejected outcomes | Implements the Web Push protocol and VAPID signing so the server can deliver to browser push services without custom cryptography |

### Server testing

| Solution                         | How it is used here                                                                                  | Why it is used                                                                                                                 |
| -------------------------------- | ---------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------ |
| xUnit                            | `tests/FieldEventManagement.Backend.Tests` and `tests/FieldEventManagement.Agent.Tests`              | The standard .NET test framework, used with native test-type traits described in [TESTING_GUIDE.md](../tests/TESTING_GUIDE.md) |
| Microsoft.AspNetCore.Mvc.Testing | Hosts the real application pipeline inside integration tests                                         | Exercises endpoint routing, DI and middleware together instead of only unit-level fakes                                        |
| EF Core Sqlite (test usage)      | Test databases                                                                                       | Real relational behavior (including concurrency) without an external database server                                           |
| ReportGenerator                  | Renders collected coverage into HTML/SVG reports via [dotnet-tools.json](../tests/dotnet-tools.json) | Pinned, reproducible coverage reporting as described in [TESTING_GUIDE.md](../tests/TESTING_GUIDE.md)                          |

## Client (Angular)

### Application framework

| Solution                                                            | How it is used here                                                                                                                                                                                | Why it is used                                                                                                      |
| ------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------- |
| Angular (core, router, platform-browser, compiler)                  | The single-page application under `client/src/app`, built by the CLI builders in [angular.json](../client/angular.json)                                                                            | The repository's standard client framework: strict TypeScript, standalone components and first-party tooling        |
| Angular Forms, including the signals API (`@angular/forms/signals`) | Typed signal-based forms such as [sign-in.ts](../client/src/app/authentication/sign-in/sign-in.ts) and [assignment-dialog.ts](../client/src/app/events/assignment-dialog/assignment-dialog.ts)     | Schema-driven client forms with validation that composes with Angular signals, per the repository's form convention |
| RxJS                                                                | Stores, services and interceptors compose asynchronous event streams with timeouts and teardown (for example [push-enrollment-store.ts](../client/src/app/notifications/push-enrollment-store.ts)) | One consistent model for async composition across HTTP, hubs and browser APIs                                       |
| tslib                                                               | Runtime helpers emitted by the TypeScript compiler                                                                                                                                                 | Avoids duplicating helper code in every build output                                                                |

### User interface

| Solution              | How it is used here                                                                                                                                                   | Why it is used                                                                                                         |
| --------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------- |
| Angular Material      | Toolbar, cards, buttons, progress bars, form fields, dialogs and the header push switch; theming through `mat.theme(...)` in [styles.scss](../client/src/styles.scss) | Accessible Material components with design tokens instead of hand-built widgets; Angular CDK ships as their foundation |
| Bootstrap (grid only) | Only `bootstrap/scss/bootstrap-grid` is imported in [styles.scss](../client/src/styles.scss)                                                                          | Layout utilities without shipping the full Bootstrap CSS framework or its JavaScript                                   |

### Data, realtime and authentication

| Solution                                         | How it is used here                                                                                                                                                                                                    | Why it is used                                                                                                    |
| ------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| AG Grid (`ag-grid-angular`, `ag-grid-community`) | Event grids for dispatchers and technicians plus the notification inbox, with custom cell renderers such as [inbox-row-actions.ts](../client/src/app/events/notification-inbox/inbox-row-actions/inbox-row-actions.ts) | A feature-rich grid that remains the application's single filter/sort surface, with Angular-native cell rendering |
| `@microsoft/signalr`                             | [event-connection.ts](../client/src/app/events/event-connection.ts) builds the hub connection to the Backend's event hub                                                                                               | The official client for the server's SignalR protocol, including negotiation and reconnect                        |
| angular-oauth2-oidc                              | Authentication flow configuration, token storage and the HTTP interceptor in `client/src/app/authentication`                                                                                                           | A standards-based OIDC code-flow client that matches the OpenIddict server without hand-rolling the protocol      |

### Progressive web app

| Solution                  | How it is used here                                                                                                                                                                                                                           | Why it is used                                                                                            |
| ------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------- |
| `@angular/service-worker` | Registered in [app.config.ts](../client/src/app/app.config.ts) (production builds) with asset behavior in [ngsw-config.json](../client/ngsw-config.json); the same worker hosts the Web Push subscription lifecycle used by `browser-push.ts` | App-shell caching for update handling plus the service-worker context that Web Push subscriptions require |

### Build, quality and unit testing

| Solution                                             | How it is used here                                                                                                 | Why it is used                                                                                   |
| ---------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------ |
| `@angular/build` / `@angular/cli`                    | Application builds, dev server and the unit-test builder configured in [angular.json](../client/angular.json)       | Framework-provided build pipeline instead of a custom bundler configuration                      |
| TypeScript                                           | Type checking through `npm run typecheck` (`ngc` for the application, `tsc` for tooling)                            | Compile-time contract checking across the generated API client and feature code                  |
| ESLint with `angular-eslint` and `typescript-eslint` | Flat config in [eslint.config.mjs](../client/eslint.config.mjs), run with `--max-warnings 0`                        | Framework-aware lint rules for templates and TypeScript without warnings being tolerated         |
| Prettier with `prettier-plugin-organize-imports`     | Consistent formatting; also reformats the generated API client after `npm run generate:api`                         | One formatter for handwritten and generated code, with import order kept mechanical              |
| Vitest with jsdom and `@vitest/coverage-v8`          | Unit tests through the Angular unit-test builder (`npm test`), running in a simulated browser DOM provided by jsdom | Fast TypeScript-native unit testing integrated with the Angular CLI, plus V8 coverage collection |

### End-to-end testing

| Solution   | How it is used here                                                                                                                                 | Why it is used                                                                                                 |
| ---------- | --------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| Playwright | The `client/e2e` suite (`npm run test:browser`), configured in [playwright.config.ts](../client/playwright.config.ts) with the Desktop Edge channel | Real-browser acceptance for workflows the unit suite cannot cover, including push and closed-browser scenarios |

## Repository tooling and infrastructure

| Solution                    | How it is used here                                                                                                                                                                                                    | Why it is used                                                                                                       |
| --------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------- |
| Docker Compose              | [compose.yaml](../compose.yaml) defines the SQL Server, Backend, Agent and client services with TLS certificates and health-gated startup                                                                              | Reproducible local orchestration of the full system through one declared file                                        |
| OpenAPI Generator           | [compose.openapi.yaml](../compose.openapi.yaml) runs `typescript-angular` generation offline (`network_mode: none`) into `client/src/app/api/generated` from the checked-in contract, driven by `npm run generate:api` | Regenerates the client SDK from the contract instead of hand-maintaining DTOs; digest-pinned for reproducible output |
| Eclipse Mosquitto, RabbitMQ | Declared only under the `future-brokers` profile in [compose.yaml](../compose.yaml) with configs in `brokers/`                                                                                                         | Checked-in optional infrastructure only; no runtime Agent broker listeners are implemented                           |

## Components that are not open source

Listed for completeness so the inventory above is not mistaken for the entire stack:

- **Microsoft SQL Server 2022 (Developer)** — the Backend's system of record in [compose.yaml](../compose.yaml); proprietary Microsoft licensing, free for development use.
- **Microsoft Edge** — the browser channel configured for the Playwright end-to-end suite in [playwright.config.ts](../client/playwright.config.ts).

## Selection principles

- Prefer framework-provided tools (Angular CLI builders, ASP.NET Core OpenAPI, EF migrations,
  SignalR) over custom infrastructure; add tooling only for a concrete requirement the framework
  cannot satisfy.
- Keep one canonical owner per contract: the OpenAPI snapshot owns REST shapes and
  `ingestion.proto` owns the gRPC shapes; no duplicated definitions on either side.
- Pin exact versions in the owner file listed under [Version pinning](#version-pinning) and verify
  package APIs against official documentation before upgrading.
- Keep dependencies explicit and acyclic, and avoid speculative layers, interfaces or adapters
  without a concrete consumer.
