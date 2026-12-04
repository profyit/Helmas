# Open-source solutions guide

This guide inventories the open-source solutions used by the .NET server and the Angular client,
explains how each one is used in this repository, and records why it was chosen. Overall system
design and decision records live in [ARCHITECTURE.md](../ARCHITECTURE.md); setup and operation
commands live in [APPLICATION_SETUP.md](../APPLICATION_SETUP.md). This guide owns only the
third-party component inventory. When a solution is added, replaced or removed, update its pin and
this guide in the same change.

## Version pinning

| Where                                                       | What is pinned                                                                                                    |
| ----------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| [Directory.Packages.props](../Directory.Packages.props)     | Every .NET NuGet package version through central package management                                              |
| [global.json](../global.json)                               | .NET SDK 10.0.404 (patch roll-forward only, no prereleases)                                                       |
| [tests/dotnet-tools.json](../tests/dotnet-tools.json)       | The ReportGenerator global tool used for coverage rendering                                                       |
| [client/package.json](../client/package.json)               | Exact npm versions (no version ranges), the Node/npm engine range and the pinned npm package manager              |
| [compose.yaml](../compose.yaml)                             | Container image tags for SQL Server, the .NET runtime and the optional future brokers                             |
| [compose.openapi.yaml](../compose.openapi.yaml)             | The OpenAPI Generator image, pinned by tag and digest                                                             |

Upgrades check the pinned package APIs against the installed framework's official documentation
before any code change, then update the pin and this inventory together.

## Server (.NET)

Both `FieldEventManagement.Backend` and `FieldEventManagement.Agent` are ASP.NET Core applications;
the solutions below are grouped by the responsibility they serve.

### API surface and validation

| Solution         | How it is used here                                                                                                                                                | Why it is used                                                                                                            |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------- |
| Carter           | Feature endpoints are `ICarterModule` classes (for example [WorkflowEndpoints.cs](../server/FieldEventManagement.Backend/Features/Workflow/WorkflowEndpoints.cs)) registered through `MapCarter()` in both `Program.cs` files | Keeps minimal-API routes organized per feature without introducing MVC controllers or a hand-rolled route aggregator       |
| FluentValidation | `AbstractValidator<T>` rule sets run at process boundaries: workflow commands in [EventCommand.cs](../server/FieldEventManagement.Backend/Features/Workflow/EventCommand.cs), ingestion payloads in [EventPayloadValidator.cs](../server/contracts/EventPayloadValidator.cs) and broker messages in the Agent | One declarative rule definition per command/payload that both server processes apply at their admission boundaries           |
| Microsoft.AspNetCore.OpenApi | `AddOpenApi()`/`MapOpenApi()` serve `/openapi/v1.json`; the snapshot [backend-openapi.json](../server/contracts/backend-openapi.json) is checked in and drives the generated Angular client | Gives REST one canonical contract owner so server schemas and the client SDK cannot drift independently (see [ANGULAR_DEVELOPMENT.md](../client/ANGULAR_DEVELOPMENT.md)) |

### Identity and authorization

| Solution   | How it is used here                                                                                                                                          | Why it is used                                                                                                              |
| ---------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------- |
| OpenIddict | The Backend hosts an OAuth2/OIDC server with token, authorization and end-session endpoints passthrough plus local token validation ([AuthenticationRegistration.cs](../server/FieldEventManagement.Backend/Authentication/AuthenticationRegistration.cs)); the Agent is a confidential OIDC client for machine tokens ([AgentAuthenticationRegistration.cs](../server/FieldEventManagement.Agent/Authentication/AgentAuthenticationRegistration.cs)) | Standards-compliant identity hosted inside the repository, with no external identity provider, and one library covering both the server and the machine-client side |
| ASP.NET Core Identity (EntityFrameworkCore package) | `AddIdentityCore<AppUser>` with roles and EF-backed stores in the Backend | Provides user, role and sign-in persistence that plugs into the OpenIddict server instead of maintaining custom credential storage |

### Persistence

| Solution                    | How it is used here                                                                                                                                          | Why it is used                                                                                                                                    |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------- |
| Entity Framework Core (SqlServer) | [AppDbContext.cs](../server/FieldEventManagement.Backend/Persistence/AppDbContext.cs), migrations applied on startup, SQL Server as the system of record      | Migrations, concurrency and query mapping for the relational domain model without hand-written SQL                                                 |
| Entity Framework Core (Sqlite)    | The Agent's durable intake queue ([DurableQueueRegistration.cs](../server/FieldEventManagement.Agent/Configuration/DurableQueueRegistration.cs)) and test databases | Gives the Agent a file-based durable store with no server dependency, so intake keeps working independently of SQL Server availability              |
| Entity Framework Core (Design)    | Migration scaffolding only (`PrivateAssets="all"`)                                                                                                            | Developer-time tooling that must not become a runtime dependency of the published applications                                                      |

### Workflow

| Solution | How it is used here                                                                                                                                                | Why it is used                                                                                                                   |
| -------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------- |
| Stateless | [EventStateMachine.cs](../server/FieldEventManagement.Backend/Domain/Events/EventStateMachine.cs) defines the event lifecycle as states, triggers and permitted transitions, and `Mermaid()` renders the same definition as a diagram | An explicit, testable transition table is the single source for both runtime enforcement and the documented lifecycle, so the two cannot disagree |

### Transport and contracts

| Solution                      | How it is used here                                                                                                                                          | Why it is used                                                                                                                     |
| ----------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------ |
| gRPC (`Grpc.AspNetCore`, `Grpc.Net.ClientFactory`, health-check packages) | The Backend exposes `IngestionGrpcService`; the Agent registers a typed `IngestionClient` plus a health client ([DurableQueueRegistration.cs](../server/FieldEventManagement.Agent/Configuration/DurableQueueRegistration.cs)) | Typed, contract-first binary delivery for machine ingestion with generated stubs and standard health probing                          |
| `Grpc.Tools` + Google.Protobuf | [ingestion.proto](../server/contracts/ingestion.proto) is compiled into shared C# for both processes (`PrivateAssets="all"` on the tooling package)          | The protobuf file owns the ingestion contract once; neither side hand-writes message classes                                         |

### Realtime and notifications

| Solution                     | How it is used here                                                                                                                                          | Why it is used                                                                                                              |
| ---------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------ |
| SignalR (ASP.NET Core shared framework) | `AddSignalR()` and `MapHub<EventHub>()` with authorization in the Backend; the client uses the official JavaScript client | A negotiated, authenticated connection for live event updates, with reconnect handling provided by the framework                |
| Lib.Net.Http.WebPush         | [PushSender.cs](../server/FieldEventManagement.Backend/Features/Push/PushSender.cs) builds VAPID authentication, sends the payload and maps provider status codes to accepted/expired/retry/rejected outcomes | Implements the Web Push protocol and VAPID signing so the server can deliver to browser push services without custom cryptography |

### Server testing

| Solution                    | How it is used here                                                                                                                                          | Why it is used                                                                                                            |
| --------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------- |
| xUnit                       | `tests/FieldEventManagement.Backend.Tests` and `tests/FieldEventManagement.Agent.Tests`                                                                     | The standard .NET test framework, used with native test-type traits described in [TESTING_GUIDE.md](../tests/TESTING_GUIDE.md) |
| Microsoft.AspNetCore.Mvc.Testing | Hosts the real application pipeline inside integration tests                                                                                          | Exercises endpoint routing, DI and middleware together instead of only unit-level fakes                                     |
| EF Core Sqlite (test usage) | Test databases                                                                                                                                                 | Real relational behavior (including concurrency) without an external database server                                         |
| ReportGenerator             | Renders collected coverage into HTML/SVG reports via [dotnet-tools.json](../tests/dotnet-tools.json)                                                          | Pinned, reproducible coverage reporting as described in [TESTING_GUIDE.md](../tests/TESTING_GUIDE.md)                        |

## Client (Angular)

### Application framework

| Solution                          | How it is used here                                                                                                                                          | Why it is used                                                                                                                   |
| --------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------- |
| Angular (core, router, platform-browser, compiler) | The single-page application under `client/src/app`, built by the CLI builders in [angular.json](../client/angular.json) | The repository's standard client framework: strict TypeScript, standalone components and first-party tooling                        |
| Angular Forms, including the signals API (`@angular/forms/signals`) | Typed signal-based forms such as [sign-in.ts](../client/src/app/authentication/sign-in/sign-in.ts) and [assignment-dialog.ts](../client/src/app/events/assignment-dialog/assignment-dialog.ts) | Schema-driven client forms with validation that composes with Angular signals, per the repository's form convention                 |
| RxJS                              | Stores, services and interceptors compose asynchronous event streams with timeouts and teardown (for example [push-enrollment-store.ts](../client/src/app/notifications/push-enrollment-store.ts)) | One consistent model for async composition across HTTP, hubs and browser APIs                                                     |
| tslib                            | Runtime helpers emitted by the TypeScript compiler                                                                                                            | Avoids duplicating helper code in every build output                                                                              |

### User interface

| Solution            | How it is used here                                                                                                                                          | Why it is used                                                                                                              |
| ------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------ |
| Angular Material   | Toolbar, cards, buttons, progress bars, form fields, dialogs and the header push switch; theming through `mat.theme(...)` in [styles.scss](../client/src/styles.scss) | Accessible Material components with design tokens instead of hand-built widgets; Angular CDK ships as their foundation         |
| Bootstrap (grid only) | Only `bootstrap/scss/bootstrap-grid` is imported in [styles.scss](../client/src/styles.scss)                                                                | Layout utilities without shipping the full Bootstrap CSS framework or its JavaScript                                          |

### Data, realtime and authentication

| Solution                 | How it is used here                                                                                                                                          | Why it is used                                                                                                                |
| ------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------- |
| AG Grid (`ag-grid-angular`, `ag-grid-community`) | Event grids for dispatchers and technicians plus the notification inbox, with custom cell renderers such as [inbox-row-actions.ts](../client/src/app/events/notification-inbox/inbox-row-actions/inbox-row-actions.ts) | A feature-rich grid that remains the application's single filter/sort surface, with Angular-native cell rendering                |
| `@microsoft/signalr`     | [event-connection.ts](../client/src/app/events/event-connection.ts) builds the hub connection to the Backend's event hub                                      | The official client for the server's SignalR protocol, including negotiation and reconnect                                      |
| angular-oauth2-oidc      | Authentication flow configuration, token storage and the HTTP interceptor in `client/src/app/authentication`                                                  | A standards-based OIDC code-flow client that matches the OpenIddict server without hand-rolling the protocol                      |

### Progressive web app

| Solution                   | How it is used here                                                                                                                                          | Why it is used                                                                                                              |
| -------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------ |
| `@angular/service-worker`  | Registered in [app.config.ts](../client/src/app/app.config.ts) (production builds) with asset behavior in [ngsw-config.json](../client/ngsw-config.json); the same worker hosts the Web Push subscription lifecycle used by `browser-push.ts` | App-shell caching for update handling plus the service-worker context that Web Push subscriptions require                      |

### Build, quality and unit testing

| Solution                                        | How it is used here                                                                                                                                     | Why it is used                                                                                                    |
| ----------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------- |
| `@angular/build` / `@angular/cli`               | Application builds, dev server and the unit-test builder configured in [angular.json](../client/angular.json)                                            | Framework-provided build pipeline instead of a custom bundler configuration                                         |
| TypeScript                                      | Type checking through `npm run typecheck` (`ngc` for the application, `tsc` for tooling)                                                                  | Compile-time contract checking across the generated API client and feature code                                     |
| ESLint with `angular-eslint` and `typescript-eslint` | Flat config in [eslint.config.mjs](../client/eslint.config.mjs), run with `--max-warnings 0`                                                        | Framework-aware lint rules for templates and TypeScript without warnings being tolerated                             |
| Prettier with `prettier-plugin-organize-imports` | Consistent formatting; also reformats the generated API client after `npm run generate:api`                                                             | One formatter for handwritten and generated code, with import order kept mechanical                                  |
| Vitest with jsdom and `@vitest/coverage-v8`     | Unit tests through the Angular unit-test builder (`npm test`), running in a DOM-less jsdom environment                                                   | Fast TypeScript-native unit testing integrated with the Angular CLI, plus V8 coverage collection                     |

### End-to-end testing

| Solution        | How it is used here                                                                                                                                     | Why it is used                                                                                                     |
| --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------- |
| Playwright      | The `client/e2e` suite (`npm run test:browser`), configured in [playwright.config.ts](../client/playwright.config.ts) with the Desktop Edge channel        | Real-browser acceptance for workflows the unit suite cannot cover, including push and closed-browser scenarios          |

## Repository tooling and infrastructure

| Solution                  | How it is used here                                                                                                                                          | Why it is used                                                                                                              |
| ------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------ |
| Docker Compose            | [compose.yaml](../compose.yaml) defines the SQL Server, Backend, Agent and client services with TLS certificates and health-gated startup                    | Reproducible local orchestration of the full system through one declared file                                               |
| OpenAPI Generator         | [compose.openapi.yaml](../compose.openapi.yaml) runs `typescript-angular` generation offline (`network_mode: none`) into `client/src/app/api/generated` from the checked-in contract, driven by `npm run generate:api` | Regenerates the client SDK from the contract instead of hand-maintaining DTOs; digest-pinned for reproducible output          |
| Eclipse Mosquitto, RabbitMQ | Declared only under the `future-brokers` profile in [compose.yaml](../compose.yaml) with configs in `brokers/`                                              | **Future option, not a runtime dependency of the working flow**: alternative delivery adapters reserved for a later decision  |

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
