# Compliance

Compliance is a Native AOT ASP.NET Core backend built on Portia. The web client is maintained separately in [bdgrz/compliance-web](https://github.com/bdgrz/compliance-web).

## Repository layout

| Path | Responsibility |
| --- | --- |
| `src/Compliance.Common` | Contracts and primitives shared across process boundaries |
| `src/Compliance.Core` | Application composition and Portia/Fitz infrastructure |
| `src/Compliance.Host.Api` | HTTP API and OpenAPI host |
| `src/Compliance.Host.Mcp` | MCP HTTP host |
| `src/Compliance.Host.Worker` | Projection, reactor, and background worker host |
| `src/Compliance.Hosting`, `src/Compliance.Hosting.Web` | Shared host configuration and HTTP hosting support |
| `src/Compliance.App` | Legacy combined host retained for compatibility and existing integration tests |
| `test/Compliance.{Common,Core,Host.Api,Host.Mcp,Host.Worker}.Tests` | Project-owned tests |
| `test/Compliance.Tests` | Existing backend unit and integration suites |
| [bdgrz/compliance-web](https://github.com/bdgrz/compliance-web) | Web client source and client-specific tests in a separate repository |

Dependencies point inward: the hosts use shared hosting and core projects; Core references Common. Common does not reference the hosts. All code uses the `Bdgrz.Compliance` root namespace and `Bdgrz.Compliance.*` assembly names.

The web client consumes the backend API contract and owns its source, build, and
test configuration in its separate repository.

The [domain model](docs/proposed/README.md) is the source of truth for business rules, aggregates, commands, events, processes, and reactors. [Architecture decisions and diagrams](docs/architecture/README.md) describe system structure and technical boundaries.

## Prerequisites

- .NET SDK 11.0.100 (selected by `global.json`)
- Docker with Compose
- A GitHub token that can read the Cntryl package registry

Copy `.env.example` to `.env` and set `GITHUB_ACTOR` and `GITHUB_TOKEN` for .NET package restore. Run the backend checks independently:

```console
dotnet restore Compliance.slnx
dotnet build Compliance.slnx --configuration Release --no-restore
docker compose -f test/Compliance.Tests/Cassie/compose.yml up -d
export COMPLIANCE_CASSIE_TEST_CONNECTION_STRING='Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=compliance-cassie-test;SSL Mode=Disable;Timeout=15'
export Cassie__ConnectionString="$COMPLIANCE_CASSIE_TEST_CONNECTION_STRING"
dotnet test --solution Compliance.slnx --configuration Release --no-build --max-parallel-test-modules 1 -- --filter-query '/[(Category!=BrokerIntegration)&(Category!=WebIntegration)&(Category!=CassieIntegration)&(Category!=FullStackE2E)]'
```

`Directory.Packages.props` centrally selects direct package versions and compatible transitive versions through NuGet transitive pinning. Microsoft.OpenApi stays on its compatible 2.x line because ASP.NET Core 10 requires a version below 3.0.0.

## Running locally

This checkout uses Portia 0.17.3 and Fitz .NET 4.5.3. Local Compose uses the `latest` Fitz and Cassie images; it does not migrate or delete existing data volumes.

The read models use `Cntryl.Portia.Cassie` and its native Cassie client; Fitz remains the event store. Application startup creates the read-model tables; Portia owns projection transactions, checkpointing, concurrency and retry behavior. Configure `Cassie:ConnectionString` (or `Cassie__ConnectionString`) on all hosts. The [implementation ledger](docs/proposed/implementation-progress.md) tracks the remaining Fitz read-store conversions.

The repository tests above use a separate memory-backed Cassie service and isolated native databases. Stop that service with `docker compose -f test/Compliance.Tests/Cassie/compose.yml down` before starting the development topology on the same ports. Development Compose uses persistent Cassie storage.

Compose starts one API, one MCP host, three workers, Fitz, Cassie, and the Sqrzl S3 emulator:

```console
docker compose up --build
```

The API is available at `http://127.0.0.1:8080` and MCP at `http://127.0.0.1:8081/mcp`. Set `COMPLIANCE_HTTP_PORT` and `COMPLIANCE_MCP_HTTP_PORT` to change the published ports. An ingress can route `/mcp` and the API through the same external origin.

To run the hosts directly while their dependencies remain in Compose, start the dependencies and run each host in a separate shell with the same environment:

```console
docker compose up --detach storage broker cassie
export Cassie__ConnectionString='Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=compliance-local-secret;SSL Mode=Disable;Timeout=30'
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:8080 dotnet run --project src/Compliance.Host.Api
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://127.0.0.1:8081 dotnet run --project src/Compliance.Host.Mcp
DOTNET_ENVIRONMENT=Development dotnet run --project src/Compliance.Host.Worker
```

The legacy `Compliance.App` host still accepts `COMPLIANCE_HOST_MODE=standalone`, `api`, or `worker` for compatibility. The separate host projects select their role by executable. Local Compose enables email-based developer authentication with `BDGRZ_DEVELOPER_AUTH=true`; developer authentication is rejected outside Development.

Any signed-in user with a verified email address may create an organization. Suspension, reactivation, and platform tenant listings require a current operator. Configure `PlatformOperators:UserIds:0`, `PlatformOperators:UserIds:1`, and so on with the initial Bdgrz platform user UUIDs. The configuration seeds an empty roster once; subsequent HTTP or MCP grants and revocations are authoritative, and restart never restores a revoked operator. An operator cannot revoke the last operator or grant an unknown platform user UUID. Local developer identities are treated as operators only while developer authentication is enabled.

Production organization registration requires a legal name. The server checks the creator's verified email directory; callers omit `first_administrator_email`, which is retained only for local developer invitation compatibility. The tenant registration event identifies that creator as its first Org Admin with `client_personnel` affiliation. The worker materializes membership and administrator grants; the tenant remains provisioning until those grants and its slug are ready. Historical registrations replay with their original activation rule. Firm staff invitations create an explicit `firm_staff` membership but team grants alone confer no business access, including historical grants. Operators can inspect members, suspend or reactivate an active organization, and change its slug. The previous slug resolves only for existing members and is never assigned to another organization.

## Authentication

Badgers delegates authentication to an external OpenID Connect provider such as Auth0 or Microsoft Entra ID. It does not host passwords or a client secret. Production fails at startup unless these settings are supplied:

| Setting | Purpose |
| --- | --- |
| `Compliance__Authentication__Authority` | HTTPS issuer/authority URL |
| `Compliance__Authentication__Audience` | Audience expected in API access tokens |
| `Compliance__Authentication__ClientId` | Public browser application client ID |
| `Compliance__Authentication__Scopes` | Space-delimited OIDC and API scopes; must include `openid` |
| `Compliance__Authentication__AuthorizationAudience` | Optional Auth0-style `audience` authorization parameter |
| `BDGRZ_SESSION_SIGNING_KEY` | At least 32 bytes used to sign the HttpOnly Badgers session JWT |

For Entra, put the delegated API scope (for example, `api://.../Compliance.Read`) in `Scopes`. For Auth0, set the API identifier in both the server `Audience` and, when needed, `AuthorizationAudience`.

## HTTP boundaries and operations

- Application APIs live under `/v1`.
- The backend does not serve SPA assets or client-side routes.
- OpenAPI 3.1 is exposed at `/openapi/v1.json` and `/openapi/v1.yml`. API-user operations declare the existing `bdgrz_session` cookie (`BdgrzSessionCookie`) or bearer JWT (`BdgrzBearer`) as alternative authentication mechanisms. Request authorizers still verify actor identity, tenant membership, and operation permissions. Anonymous routes have no global API-user security requirement.
- `/health/live` reports that the process can answer HTTP.
- `/health/ready` and the compatibility alias `/healthz` become healthy after the host's startup completes. The API and MCP hosts expose their own HTTP health endpoints.
- API errors use RFC Problem Details and include a `trace_id`.
- Authenticated users can reserve, list, inspect, and verify their own email addresses. Challenge issuance and completion use Portia commands.
  `GET /v1/email-challenges` reports
  `not_issued`, `pending`, `failed`, `delivered`, `expired`, or `verified` to the owner.
  Email ownership and verification are HTTP-only; they are not MCP tools.

Development and tests default to `MockEmailChallengeDelivery`. Production defaults to Portia's
Amazon SES sender. Set `Compliance:EmailDelivery:FromAddress`, `AWS_REGION`, and an AWS default-chain
credential with SES send permission on the hosts that send email. The sender disables SDK retries
because an SES retry after a lost response can duplicate a message. SES acceptance is not inbox
delivery; Portia reports accepted, rejected, or unknown, and unknown attempts are never resent
automatically. Neither events nor responses contain the plaintext token. Keep an active 32-byte
base64 token key under `Compliance:EmailDelivery:TokenKeys:<key-id>` and use the same key ring and
active key ID on all hosts. Keep a previous key configured until all challenges and
invitations issued with it expire (up to 7 days). Reissuing replaces a challenge and invalidates its
previous token. The `.env.example` remains suitable for local mock delivery.

The API commits only a token hash and key ID under the client-chosen invitation ID; the invitation
delivery process (not the invitation stream) derives the seven-day invitation token and keeps its
attempt result in its own process record. A provider-accepted invitation is not proof of delivery.
An unknown SES outcome, or a resumed send attempt whose provider result was never recorded, blocks
automatic resend for that attempt; a known failure requires an administrator to invite again under a
new invitation ID after the cause is fixed. At most one
invitation is pending per mailbox: a second invitation ID for the same address conflicts until the
first is accepted, expired, or failed. Development and tests default to
`MockTenantInvitationDelivery` in the worker that sent the invitation. Invitation acceptance and
email verification are human HTTP flows and have no MCP tools; operator invitation management,
organization queries, lifecycle, and slug operations use both HTTP and MCP.

### Weekly work digest delivery

Weekly digests use the same Portia SES sender and from address as email verification and tenant
invitations. Development defaults to an in-process mock transport; setting
`Compliance:EmailDelivery:Mode=smtp` selects the compatibility SMTP transport. In non-Development
deployments, configure SES and the digest link settings on each host; startup validates these settings.

The digest link settings are:

| Setting | Requirement |
| --- | --- |
| `Compliance__WorkDigest__ApplicationOrigin` | Canonical HTTPS origin supplied by deployment, with no path, query, fragment, or user information |
| `Compliance__WorkDigest__ClientWorkItemRouteTemplate` | Client-owned root-relative route template containing `{tenant_id}`, `{tenant_slug}`, `{program_id}`, and `{work_item_id}` |

The client deployment must supply its actual route template and origin. The backend does not ship
or assume a user-facing route. Do not use a queue `ActionPath` or an API URL as the email link; the
client route should open the work item and obtain current authorized data from
`GET /v1/work/{work_item_id}` with its required tenant context. Opening a link grants
no access by itself.

The digest sweep runs in `Compliance.Host.Worker`. The legacy combined host also runs it in standalone and worker modes. It polls every
60 seconds by default; retry defaults are three attempts, a five-minute retry delay, a six-day
retry window, and a three-minute attempt lease. These values can be tuned with the corresponding
`Compliance__WorkDigest__*` settings shown in `.env.example`. In Development, an absent origin or
route leaves the digest worker inactive; other environments require both.

Platform operators supporting IT operations can inspect a single tenant member and week through
the read-only endpoint:
`GET /v1/system/members/{member_id}/work-digest-dispatches?week_of=YYYY-MM-DD`
with the `Tenant-Id` header. The same read-only request is exposed to authorized platform
operators through MCP as `GetWorkDigestDispatchStatus`. Tenant administrator or member privileges
alone do not grant this cross-tenant operational view. The response contains delivery state and
attempt metadata, but no recipient address, message body, SMTP/provider response, or source work
content.
An `unknown` status means the relay outcome may be ambiguous and is not automatically resent;
an interrupted attempt can also be unresolved. Definite transient SMTP rejection is retried
within the configured attempt and time limits. SMTP acceptance and ledger persistence cannot
guarantee exactly-once physical delivery.

## Tests and containers

Backend feature development uses TDD with unit tests. The backend unit-test
command is:

```console
dotnet test --solution Compliance.slnx --configuration Release --no-build --max-parallel-test-modules 1 -- --filter-query '/[(Category!=BrokerIntegration)&(Category!=WebIntegration)&(Category!=CassieIntegration)&(Category!=FullStackE2E)]'
```

Pull request CI runs code quality, unit, Cassie, Fitz, and E2E test jobs in parallel; the E2E lane also includes web integration tests. The named project test suites run alongside the existing `Compliance.Tests` suite. See [CONTRIBUTING.md](CONTRIBUTING.md) for the current delivery loop.

Each host has a Dockerfile that publishes a separate Native AOT executable using a chiseled runtime with ICU and time-zone data. The publish workflow runs only after CI succeeds (or by explicit manual dispatch), builds each host on native AMD64 and ARM64 runners, and assembles multi-platform manifests. Images include BuildKit provenance and SBOM attestations. `sha-<commit>` and `latest` tags are emitted; a SemVer tag is created only when it does not already exist.

## Versioning and observability

GitVersion derives repository and container versions from `GitVersion.yml`. Package versioning can evolve independently; .NET assembly identity remains the stable `1.0.0.0` declared at the repository root.

Runtime observability stays BCL-first: ASP.NET Core structured logs, request activities, health checks, and Problem Details trace identifiers are available without binding the application layers to a telemetry vendor. OpenTelemetry export belongs in an optional Portia telemetry adapter when deployment requirements call for it.

See [CONTRIBUTING.md](CONTRIBUTING.md) for the change workflow and [SECURITY.md](SECURITY.md) for private vulnerability reporting.
