# Compliance Core Repository Instructions

## Repository Role

This is the backend repository. It owns the .NET API, domain behavior, authorization,
persistence integration, MCP tools, and the OpenAPI contract. The web, iOS, and Android
clients are maintained in separate repositories and must not redefine backend policy or
depend on `Badger.Common`.

Use these as source authority:

- `docs/proposed/README.md` and `docs/proposed/contexts/` for domain rules, aggregates,
  commands, events, and reactor outcomes.
- `docs/proposed/implementation-progress.md` and `docs/proposed/reviews/` for what is
  implemented and where implementation evidence is partial.
- `docs/architecture/` for system-wide technical decisions.
- `docs/proposed/README.md` also distinguishes approved model behavior from runtime
  qualification; a proposal or ADR does not by itself prove that current code implements it.

## Architecture

The solution follows Portia's project roles:

- `src/Badger.Common`: data-only contracts and values shared across process boundaries.
- `src/Badger.Core`: domain owners, handlers, authorizers, processes/reactors, projectors,
  repositories, ports, and feature registration.
- `src/Badger.Adapters.*`: provider implementations and provider-local registration.
- `src/Badger.Host`: shared composition and provider bindings.
- `src/Badger.Host.Api`, `src/Badger.Host.Mcp`, and `src/Badger.Host.Worker`:
  independent entry points for their transports and background work.
- `src/Badger.Host.Web`: HTTP support shared by entry points.

Dependencies point inward: entry points use `Badger.Host`; shared Host composes Core and
adapters; adapters implement Core ports and never depend on hosts; Core uses Common and must
not gain provider or host dependencies. Common stays independent of Core and hosts. There is no
combined application host; local development uses the API, MCP, and worker projects separately.

Core behavior is organized by capability under `Features/<FeatureName>`. Within a feature,
Common normally owns cross-process commands, events, queries, and models; Core owns
aggregates, handlers, authorizers, processes, projectors, reactors, and read infrastructure.
Entry point projects adapt HTTP/MCP requests and process-level concerns.

Persistence and infrastructure use:

- Portia for event streams, commands, process state, and MCP/HTTP dispatch.
- Fitz for event platform integration and read/projection backing.
- Cassie for native read models in the implementation areas that use it.
- Provider services are composed through `Badger.Adapters.*` by `Badger.Host`; integration
  tests and broker tests should declare their required category and setup.

Portia generates JSON metadata for its transports. The remaining System.Text.Json contexts
provide metadata for application-owned serialization, including persistence, content digests,
and ASP.NET endpoints that serialize directly. Project composition and shared JSON metadata
belong at project roots.

HTTP and MCP both dispatch through transport-independent requests, authorization, guards,
and handlers. Preserve the existing `/api/v1` behavior unless an explicitly scoped change also
updates the OpenAPI contract and wire tests. ADR 0011 describes the target resource-oriented
HTTP direction, including `Tenant-Id` header tenancy and snake_case wire names; it may describe
a desired migration rather than every current route.

## Build, Format, and Test

Prerequisites:

- .NET SDK `11.0.100`, selected by `global.json`.
- Docker with Compose for integration/Cassie-backed validation.
- Copy `.env.template` and `.env.secrets-template` to `.env` and `.env.secrets`.
  Set `GITHUB_ACTOR` in `.env` and `GITHUB_TOKEN` in `.env.secrets`. The restore
  helper can fill missing package credentials from an authenticated `gh` session.

Restore and build:

```sh
./scripts/dotnet-restore.sh
dotnet format whitespace Badger.slnx --verify-no-changes --no-restore
dotnet build Badger.slnx --configuration Release --no-restore
```

The build is warning-free and analyzer-heavy: style and analyzer diagnostics are errors.
Do not suppress or weaken analyzer rules to make a validation run pass.

Run the CI unit-test selection:

```sh
dotnet test --solution Badger.slnx --configuration Release --no-build --max-parallel-test-modules 1 -- \
  --filter-query '/[(Category!=BrokerIntegration)&(Category!=WebIntegration)&(Category!=CassieIntegration)&(Category!=FullStackE2E)]'
```

Add and run a focused failing test first for behavior changes. Run one test method:

```sh
dotnet test --project test/Badger.Tests/Badger.Tests.csproj \
  --configuration Release --no-restore -- \
  --filter-method '*ShouldExpectedOutcomeGivenCondition*'
```

Run one test class or feature namespace with a broader filter:

```sh
dotnet test --project test/Badger.Tests/Badger.Tests.csproj \
  --configuration Release --no-restore -- \
  --filter-namespace 'Badger.Tests.Features.Workforce*'

dotnet test --project test/Badger.Tests/Badger.Tests.csproj \
  --configuration Release --no-restore -- \
  --filter-class '*ServiceIdentityTests*'
```

After a focused test passes, rebuild before `--no-build` full-suite runs:

```sh
dotnet build Badger.slnx --configuration Release --no-restore
dotnet test --solution Badger.slnx --configuration Release --no-build --max-parallel-test-modules 1 -- \
  --filter-query '/[(Category!=BrokerIntegration)&(Category!=WebIntegration)&(Category!=CassieIntegration)&(Category!=FullStackE2E)]'
```

For integration validation using the repository's isolated Cassie service:

```sh
docker compose --env-file .env --env-file .env.secrets -f test/Badger.Tests/Cassie/compose.yml up -d
export COMPLIANCE_CASSIE_TEST_CONNECTION_STRING='Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=compliance-cassie-test;SSL Mode=Disable;Timeout=15'
export CASSIE_CONNECTION_STRING="$COMPLIANCE_CASSIE_TEST_CONNECTION_STRING"
dotnet test --solution Badger.slnx --configuration Release --no-build --max-parallel-test-modules 1 -- \
  --filter-query '/[(Category!=BrokerIntegration)&(Category!=WebIntegration)&(Category!=FullStackE2E)]'
docker compose --env-file .env --env-file .env.secrets -f test/Badger.Tests/Cassie/compose.yml down
```

Run the hand-authored spec/tool checks when changing proposed catalog or implementation
coverage files:

```sh
node --test tools/test/*.test.mjs
node tools/validate-aggregate-spec.mjs
node tools/check-implementation-coverage.mjs
```

Run locally with Docker Compose:

```sh
docker compose --env-file .env --env-file .env.secrets up --build
```

The API is available at `http://127.0.0.1:8080`. MCP is available at `http://127.0.0.1:8081/mcp`.

## Key Code Conventions

- Follow `.editorconfig`: UTF-8/LF/final newline, four-space C# indentation, file-scoped
  namespaces, one top-level C# type per matching file, and namespace matching folder
  structure. Use `PascalCase` types and members, `I` prefixes for interfaces, and
  `_camelCase` private fields.
- Package versions are centrally managed by `Directory.Packages.props`; do not add a
  project-local version unless the repository package policy requires a deliberate override.
- HTTP route/query parameter names and JSON properties use `snake_case`. Event, command,
  aggregate, and request names remain explicit domain vocabulary. UUID identifiers are
  normally named `*_id`; keys owned by another system are `*_reference`.
- Product code belongs under capability folders such as `Features/<FeatureName>`. Process-level
  API/worker concerns belong under `src/Badger.Host.Api/Hosting`.
- Keep HTTP and MCP adapters thin. Bind identities, tenant scope, operation intent, and
  expected revisions once at transport entry; verify actor identity, tenant membership,
  and operation permissions in authorizers/handlers. Do not rely on route shape or an
  untrusted body to establish tenant isolation.
- Preserve event facts and replay behavior. Aggregate retries should accept exact intent
  idempotently and refuse changed intent. A stale `expected_revision` or competing append
  should conflict instead of fabricating a fact or changing historical meaning.
- Keep aggregate invariants atomic in one owner. Cross-owner reads, projections, and reactor
  outcomes do not establish an atomic invariant unless explicitly coordinated. When aggregate
  work is scoped, implement only that aggregate/domain event slice; handlers, reactors,
  projectors, API routes, and MCP wiring require separate explicit scope.
- Tests use xUnit and `Should<ExpectedBehavior>Given<Condition>` names (optionally with
  `When<Action>`). Block-bodied tests mark `Arrange`, `Act`, and `Assert`; Cntryl test
  analyzers enforce the naming convention and build errors are not advisory.
- Cover refusal without a fact, exact repeat/no-op behavior, changed intent, replay,
  stale revisions, and competing appends where those behaviors apply.
- Keep API errors as RFC Problem Details with `trace_id`. Authentication and authorization
  must fail closed, especially for tenant context and platform-operator operations.
- Do not commit credentials or print API keys. Local environment values should remain in
  `.env.secrets`, shell environment, or the documented key/configuration locations.

## Domain and Delivery Workflow

For aggregate changes:

1. Read the relevant context document, decisions, implementation ledger, and review evidence.
2. Establish the named invariant and owner before editing. Qualify identity, lifecycle,
   keep/split/reactor decisions, replay, exact retry, and competing append behavior.
3. Add a focused behavioral RED test, run it alone, then make the smallest GREEN change.
4. Run the focused test, relevant feature namespace, formatter/build, and unit suite.
5. Preserve unrelated dirty work and stage only explicit paths for a reviewable commit.

For ordinary behavior changes, use the linked GitHub issue and project state as the delivery
source, keep branch scope focused, and review the exact immutable PR head for contract,
authorization, tenant isolation, replay, and failure gaps. `main` and `develop` CI run
restore, whitespace validation, Release build, spec tools, and backend unit tests.
