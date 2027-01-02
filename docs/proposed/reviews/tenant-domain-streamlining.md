# Tenant domain streamlining review

## Scope

The Core owns Portia registration for Tenants and Access Control. Host composition
calls `AddTenantsFeature` and `AddAccessControlFeature`; request, event, route,
stream and checkpoint identities remain unchanged. The extensions retain the
existing component registrations and worker retry policies.

PA-22 is enforced at both invitation creation and first acceptance. Invitation
creation resolves a known email owner to that tenant's Member and refuses a live
episode before acquiring the mailbox claim. Acceptance checks the actor's Member
before writing the accepted fact. A suspended episode remains live; a deprovisioned
member does not. Exact acceptance retries continue to resolve through the original
accepted operation.

The invitation reactor treats Member as the final authority for episode admission.
If registration reports the live-episode conflict, it stops before assigning teams
or activating the tenant. Other registration failures remain retryable reaction
failures.

## Adversarial seam

Jev reviewed the two-owner ordering. It found an 0.89 probability that a Member can
become live between the acceptance handler's Member read and the TenantInvitation
append. It gave 0.12 probability that preflight checks plus post-registration
suppression fully enforce PA-22.

The focused guards cover the normal paths and reactor suppression prevents the
late Member refusal from granting teams or activating the tenant. The committed
`TenantInvitationAccepted` fact can still exist in that narrow race. Fully closing
the seam requires a durable cross-owner admission protocol, which would add an
invitation state transition and event contract. This change preserves the current
event contract, so PA-22 is **not race-proof** and remains an explicit design item.

## Validation

- `TenantInvitationAdmissionTests`: 25 passed, including active and suspended
  member issue refusal, and acceptance refusal when membership became active or
  suspended after invitation creation.
- `TenantInvitationReactorTests`: 15 passed, including live-episode refusal
  suppression, activation retry, and replay-stable operation identities.
- Host and Core Release build: passed with zero warnings and errors.
- Full solution test command completed with 7,824 passed and 1,265 failed. Many
  failures require missing Cassie configuration or a running Cassie service; the
  run also reported unrelated application, criteria, and aggregate-coverage
  failures. The two changed test classes passed independently.
