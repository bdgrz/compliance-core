# Tenant domain streamlining review

## Scope

Core owns Portia registration for Tenants and Access Control. Host composition
calls `AddTenantsFeature` and `AddAccessControlFeature`; request, event, route,
stream and checkpoint identities remain unchanged. The extensions retain the
existing component registrations and worker retry policies.

PA-22 is enforced when an invitation is issued and when it is accepted. Issuance
checks the verified email's Member owner before claiming its mailbox. Acceptance
reserves the invitation for the verified user, asks Member to admit a new episode,
then records `TenantInvitationAccepted`. A live-episode refusal is recorded as a
terminal `TenantInvitationAcceptanceRefused`, and the exact mailbox generation is
released. The accepted event reactor repeats the same Member registration command
identity under the same explicit system principal. `RegisterMemberHandler`
canonicalizes trusted system principals to the persisted `system` actor, so retries
retain identical provenance before any team or activation effects are applied.

## Owner and lifecycle

`TenantInvitation` owns one offer and one acceptance lifecycle. Its states are:

| State | Action | Fact | Next state |
| --- | --- | --- | --- |
| Invited | Reserve a valid acceptance | `TenantInvitationAcceptanceStarted` | Reserved for one user |
| Reserved | Member admits the deterministic registration | `TenantInvitationAccepted` | Accepted |
| Reserved | Member refuses a live episode | `TenantInvitationAcceptanceRefused` | Refused |
| Reserved | Retry with the same user and token | No duplicate reservation | Reserved until Member resolves |
| Reserved | Another user attempts acceptance | No fact | Reserved for original user |
| Accepted or refused | Repeat an acceptance | No invitation fact; exact mailbox release is replay-safe | Terminal |

One invitation stream has at most three facts in the new path: issue, reservation,
and one terminal accepted or refused outcome. A live Member episode is decided only
on the Member stream. The invitation's preflight read is an optimization; the Member
registration write is authoritative. Unknown or transient Member outcomes leave the
invitation reserved for the same user's retry.

## Adversarial review

The earlier review found a race where a Member episode could commit after the
acceptance preflight and before the invitation append. Jev rated the old guards as
insufficient (0.89 probability the race can produce an accepted fact; 0.12 that the
old checks fully enforce PA-22).

The new handshake closes that path. A concurrency test holds two acceptance requests
after their Member preflight, then lets them race on the invitation owner; exactly
one user can reserve and complete it. A second test races one user accepting two
invitations from different verified addresses; Member admits one episode and the
other invitation records a durable refusal. Member append conflicts are reloaded so
the handler can distinguish an exact replay from a competing live episode.

Jev reviewed the final protocol with `jev-latest`, resolved to `jev-1.14.0`:

- Member refusal followed by invitation acceptance: 0.04.
- Retry recovers Member's committed registration after a lost invitation reply: 0.88.
- A different user takes over a reserved invitation: 0.06.
- Position 3 distinguishes new acceptance from legacy accepted position 2: 0.74.
- The three owner streams form one global atomic transaction: 0.04.

The position signal is moderate. Source and tests establish the exact sequence:
issue at position 1, reservation at 2, terminal accepted at 3. No other fact can
interleave, and legacy histories place accepted at 2. The reactor preserves the
legacy event-derived registration ID at position 2 and uses the stable invitation,
tenant, and user ID at position 3. Future changes to this stream ordering must update
that explicit version marker and its tests.

## Validation

- The regression test failed against the old handler: it expected `Conflict` but
  acceptance returned success after Member became live between preflight and append.
- Focused core acceptance and serialization tests: 37 passed, including the
  preflight race, competing invitation reservations, cross-invitation Member
  admission, and lost reply recovery after Member committed.
- Focused invitation directory and reactor tests: 31 passed, including refused
  status, fail-closed behavior, and stable effect replay.
- The broader `TenantInvitation` filter in `Badger.Tests` ran 72 tests: 49 passed
  and 23 failed in transport and delivery test-host setup (missing Cassie
  configuration and unregistered delivery result handlers).
- The full backend unit command ran 9,098 tests: 7,829 passed and 1,269 failed in
  environment or existing fixture boundaries, including missing
  `Cassie:ConnectionString`, host registration gaps, and unrelated feature failures.

Request and response evidence: [Jev request](tenant-invitation-acceptance-handoff-jev-request.json),
[Jev response](tenant-invitation-acceptance-handoff-jev-response.json).
