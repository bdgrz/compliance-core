# Badger vs. Portia 0.26.14: full audit

Code reading plus an analyzer build of a scratch copy. Based on commit 6770b5ae. Blocker and Major counts are the reviewers' ratings.

| Area | Aggregates | Violation | Uncertain | OK | Blocker | Major | Minor |
|---|---|---|---|---|---|---|---|
| Access control | 25 | 9 | 7 | 9 | 0 | 17 | 17 |
| Tenants, identity, workforce, firm services | 16 | 7 | 2 | 7 | 0 | 17 | 24 |
| Applications, inventory, programs, boundaries | 16 | 8 | 2 | 6 | 0 | 20 | 18 |
| Criteria, methodology, mappings, policies, commitments | 22 | 11 | 4 | 7 | 0 | 21 | 16 |
| Examinations, readiness, auditor requests, packages | 21 | 14 | 0 | 7 | 0 | 31 | 16 |
| Access reviews, policy distribution, advisor, work, exports | 22 | 8 | 7 | 7 | 0 | 20 | 15 |
| Controls, evaluations, operations, evidence, retention | 18 | 13 | 1 | 4 | 1 | 31 | 9 |
| Risks, providers, remediation, changes, incidents | 18 | 7 | 2 | 9 | 1 | 16 | 12 |
| **Total** | **158** | **77** | **25** | **56** | **2** | **173** | **127** |

## Corrections to the area reports

These override the text below where they disagree.

- **ProcessDriver.AbortAsync does have a caller:** `Applications/Reactors/ImportCancellationReactor.cs:114`. Still true: nothing in `src` lists, resumes or repairs a *quarantined* process.
- **GetMemberAccess works:** `GetTeamMemberAccessHandler` handles it and is registered in `AccessControlPortiaExtensions`. The unregistered `GetMemberAccessHandler` was a stale duplicate. An earlier version of this correction wrongly called the route broken.
- **Person-to-member links have no working command:** the only published route (`CorrelatePersonMembership`) always refuses, and `LinkPersonToMember`/`UnlinkPersonFromMember` are unregistered, so checks that read `CorrelatedUserId` cannot match.
- **Not reachable today (handlers unregistered), though some reports call them live:** `DecideTypeIEntryV3`, `RecordReadinessAssessment`, `RunDailyReadinessAssessments` (Examinations M18, M27, M28, M29 and the Readiness half of M8); `LinkPersonToMember` and related handlers (Tenants M8); `ChangeArtifactHandlingClass` (Controls M5 and the reclassification half of M4 and M9).
- **Registered but with no API or MCP route found:** the artifact disclosure and engagement-hold commands (Controls B1, M1, M2), `ReviewTypeIIOperatingPlan` (Examinations M7), `GenerateAuditPopulationExport` (M6).
- **Guests on the Administrators team (Access control M11):** `TeamRolePermissionAuthorizer.cs:198-200` still limits a guest's team permissions to their own programs.


---

## AccessControl: Portia compliance audit (read-only)

Checks: source reading only. No build, test or git write was run, and no repo file was changed.
Paths are relative to `src/Badger.Core/Features/AccessControl/` unless they start with `src/`, `test/` or `docs/`. `portia/` is the upstream cntryl/portia checkout.

**Counts.** Aggregates: 25 read (9 VIOLATION, 7 UNCERTAIN, 9 OK). Findings: 0 Blocker, 17 Major (11 NEW, 5 KNOWN, 1 partly KNOWN), 17 Minor.

### (a) Aggregates

| File (Aggregates/) | Invariant | Stream (realm/area/resource) | Bound | Verdict |
|---|---|---|---|---|
| Member.cs | One live membership per tenant and user; also the primary mark and the person link | tenant/rbac-members/Member(tenant,user) | None: suspend/reinstate, new episodes, person-link cycles and refusals | VIOLATION (M9) |
| TenantManagerGuard.cs | At least one available administrator | tenant/rbac-manager-guard/tenant | None by shape; no production command found that admits new transitions | VIOLATION, KNOWN, legacy (m1) |
| ServiceEngagementIndependence.cs | One engagement's lifecycle; also personal decisions, acceptance, staff and directory receipts | tenant/service-engagements/engagementId | None | VIOLATION, KNOWN (M7) |
| ClientServiceIndependence.cs | Client service-history epoch | tenant/client-service-independence/tenant | None | VIOLATION, KNOWN (M4) |
| PracticeIndependenceCommitment.cs | One practice per subject and client, for life | tenant/client-practice-commitments/subject | None after the permanent decision | VIOLATION, KNOWN (M6) |
| FirmProfessionalDutyDesignation.cs | One signed designation per user, duty and scope | bdgrz/firm-professional-duty-designations/id | None: use facts | VIOLATION, KNOWN (M8) |
| FirmStaffRecord.cs | One staff registration and status | bdgrz/firm-staff-records/staffId | None: use facts | VIOLATION, KNOWN (M8) |
| IndependenceRuleCatalog.cs | Current rules revision | bdgrz singleton/independence-rule-catalog | None: use facts from every tenant | VIOLATION, KNOWN (M5) |
| IndependenceRuleRatificationCatalog.cs | Current ratification | bdgrz singleton/independence-rule-ratifications | None: same | VIOLATION, KNOWN (M5) |
| Role.cs | One role's name and deletion | tenant/rbac-roles/roleId | Renames and name length uncapped | UNCERTAIN (m2) |
| TeamMember.cs | Member is on the team or not | tenant/rbac-team-members/(tenant,team,member) | Assign/remove cycle uncapped | UNCERTAIN (m2) |
| TeamRole.cs | Role is on the team at a scope or not | tenant/rbac-team-roles/(team,role,scope) | Cycle uncapped | UNCERTAIN (m2); retry bug M1 |
| RolePermission.cs | Permission is on the role or not | tenant/rbac-role-permissions/(role,permission) | Cycle uncapped | UNCERTAIN (m2); retry bug M1 |
| AccessPolicyGeneration.cs | One active policy generation | bdgrz/access-policy-generation/id | One set of facts per activation; payload capped (content 16 KiB) | UNCERTAIN, KNOWN (m3) |
| PlatformOperator.cs | One user's grant and primary mark | bdgrz/platform-operators/id | Cycles uncapped; payload 8 KiB; state bounded | UNCERTAIN, KNOWN (m3) |
| PrimaryPlatformOperators.cs | At most two platform primary seats | bdgrz/primary-platform-operators/id | Rotations uncapped; state is two seats | UNCERTAIN, KNOWN (m3) |
| PrimaryOrgAdmins.cs | One or two primary seats per tenant | tenant/primary-org-admins/tenant | No hard cap; low churn, justified in docs/proposed/local-invariants.md | OK, KNOWN |
| Team.cs | Defined, then deleted | tenant/rbac-teams/teamId | 2 facts (name length uncapped, m2) | OK |
| AccessGrant.cs | Issued once, revoked once | tenant/access-grants/grantId | 2 facts. Docs remove this owner (PA-01) | OK |
| SeparationOfDutiesWaiver.cs | One exact-scope waiver, independently approved | tenant/separation-of-duties-waivers/waiverId | 2 facts (text uncapped, m4) | OK; handler bug M2 |
| FirmStaffIdentityClaim.cs | A user belongs to one staff record forever | bdgrz/firm-staff-identity-claims/userId | 1 fact | OK |
| ProfessionalAssertionIdentityClaim.cs | An assertion ID is used once | bdgrz/professional-assertion-identity-claims/id | 1 fact | OK |
| ClientIndependenceDecision.cs | One immutable preview | tenant/client-independence-decisions/evalId | 1 fact | OK |
| PartnerIndependenceDecision.cs | One immutable partner evaluation | tenant/partner-independence-decisions/evalId | 1 fact | OK |
| EngagementManagementAcknowledgement.cs | One immutable acknowledgement | tenant/engagement-management-acknowledgements/id | 1 fact | OK |

Portia replays whole streams with no snapshots. The decorators in Readers/{ClientService,FirmStaff,PracticeCommitment,ProfessionalDuty,ServiceEngagement,TenantManagerGuard}AggregateReader.cs read the full stream a second time after each hydration, so they double the cost of six of the nine unbounded owners.

### (b) Findings

#### Blocker
None found. The authorizers I read keep tenant scope; I found no bypass or cross-tenant access.

#### Major: retry and replay

**M1. An exact retry of RemoveTeamRole or RemoveRolePermission returns Conflict.** NEW, confidence high.
- Where: Aggregates/TeamRole.cs:91-93,104-105; Aggregates/RolePermission.cs:86-88,100-101; Handlers/RemoveTeamRoleHandler.cs:28-31; Handlers/RemoveRolePermissionHandler.cs:34-37.
- Rule: command-design / validation-authority, confirm an exact retry from the hydrated owner.
- Sequence: a removal commits and the reply is lost. The client resends; the operation ID is the same because it is derived from content and expected revision. The handler overload passes `AssignmentId ?? Uuid.Empty`, which is now empty (or a later assignment), so it no longer equals the committed fact's AssignmentId and `ChangedIntent()` is returned.
- Consequence: a successful removal is reported as a conflict.
- Refutation tried: TeamRoleTests.cs:82-85 and RolePermissionTests.cs:83-86 in test/Badger.Tests replay only through the overload with an explicit assignment ID.
- Fix: in the short overload, resolve the selected prior fact (command, expected revision, actor) before deriving the assignment ID. Add handler-level retry tests.

**M2. RecordSeparationOfDutiesWaiver refuses from a projection before it checks for a retry.** NEW, high.
- Where: Handlers/RecordSeparationOfDutiesWaiverHandler.cs:33-38; display-name comparison at Aggregates/SeparationOfDutiesWaiver.cs:187-194.
- Rule: validation-authority, hydrated owner before advisory refusals; query-design, missing evidence is not a final answer.
- Sequence: the waiver commits and the reply is lost; the beneficiary is then suspended, or the membership projection lags. The retry gets a permanent Validation error. Separately, a changed display name on the requester turns an exact retry into "already exists with different terms".
- Fix: hydrate the waiver and confirm the same intent and actor ID first. Return a retryable outcome when membership evidence is missing. Do not compare display names.

#### Major: aggregate boundaries

**M3. Every authorized request replays a whole tenant area and hydrates many owners.** NEW, high.
- Where: Authorizers/TeamRolePermissionAuthorizer.cs:208-227 (scan from `EventCursor.Start`), 124-175 (hydration per assignment); bound at src/Badger.Host/BadgerServiceCollectionExtensions.cs:463-464,883-887.
- Rule: query-design, bounded scoped reads; aggregate-design, hydration is not a read path.
- Sequence: any request checks a permission. All `rbac-team-roles` history is read, then TeamRole, TeamMember, Team, Role and RolePermission are hydrated for live assignments.
- Consequence: request cost grows with all RBAC history in the tenant, including removed assignments.
- Fix: a member-scoped permission read model with its checkpoint, then verify only the owners on the selected path so that revocation stays immediate.

**M4. ClientServiceIndependence has no bound and mixes lifecycles.** KNOWN (docs/proposed/contexts/firm-services.md:99-105,577), high.
- Where: Aggregates/ClientServiceIndependence.cs:70-76,100-130,178-180,206,247,265,282,299,316.
- Rule: aggregate-design, bounded history and independent lifecycles.
- Sequence: each evaluation, personal decision and acceptance appends hold and settle facts to the single tenant stream. A live hold refuses recording a new service (178-180), which contradicts FS-11.
- Fix: one owner per service record, with pinned evidence for each decision instead of holds here.

**M5. Two global rule catalogs take use facts from every tenant's decisions.** KNOWN (firm-services.md:579), high.
- Where: Aggregates/IndependenceRuleCatalog.cs:85-93,137-161; Aggregates/IndependenceRuleRatificationCatalog.cs:87-96,143-167.
- Rule: aggregate-design, bounded history and contention.
- Consequence: platform-wide contention on two singleton streams, and any tenant's live hold blocks a rules revision or ratification.
- Fix: immutable rule versions that decisions pin by reference; no use facts on the catalogs.

**M6. PracticeIndependenceCommitment keeps appending after its permanent decision.** KNOWN (firm-services.md:198-203,580), high.
- Where: Aggregates/PracticeIndependenceCommitment.cs:134,159,174.
- Rule: aggregate-design, a terminal decision stops growth.
- Sequence: each later assignment of the same person adds about three facts although the practice is already fixed.
- Fix: once committed, answer from the committed fact and append nothing.

**M7. ServiceEngagementIndependence holds five lifecycles in one stream.** KNOWN (firm-services.md:576), high.
- Where: Aggregates/ServiceEngagementIndependence.cs:364,405,455-519,576-580,646,669,701.
- Sequence: draft amendments, decision admit/cancel cycles, rejected acceptance or assignment attempts and directory receipts are all uncapped.
- Refuted part: accepted assign/revoke pairs are bounded by staff count (Models/ServiceEngagementCommands.cs:214-216; EngagementAcceptanceAdmission.cs:324-325).
- UNCERTAIN part: PrepareDirectoryReevaluation (677-682) does not check for a pending operation, so a receipt can advance the revision while an assignment is pending. A test that interleaves the two would settle the effect.
- Fix: separate owners for acceptance, each assignment and each personal decision.

**M8. FirmStaffRecord and FirmProfessionalDutyDesignation store a use ledger.** KNOWN (firm-services.md:582-583), high.
- Where: Aggregates/FirmStaffRecord.cs:288,305,322,339; Aggregates/FirmProfessionalDutyDesignation.cs:228,248,265,286-290,304.
- Consequence: an active partner's streams grow with every decision they take part in.
- Fix: pin the revision in the deciding owner; keep only the record's own lifecycle here.

**M9. Member holds membership, the primary mark and the person link, all in uncapped cycles.** Partly KNOWN (docs/proposed/contexts/platform-access.md places the person link on Member), high.
- Where: Aggregates/Member.cs:528,546-570.
- Sequence: a person-link request that cannot proceed appends `MemberPersonLinkRefused` (557-563), one fact per new operation ID. The lifecycle expected revision is the whole-stream `Version` (528), so an unrelated person-link or primary fact makes a pending suspend fail as changed.
- Rule: aggregate-design, independent lifecycles; event-design, refusals are not facts.
- Fix: a stream per membership episode or a stated cap, a separate person-link owner, and refusals returned without an append.

#### Major: commands and processes

**M10. Member retirement cleanup saves many owners in one command.** NEW, high.
- Where: Models/MemberAuthorityCleanup.cs:89-131; also called from Handlers/RegisterMemberHandler.cs:52-60 before registration saves Member.
- Rule: command-design, one owner save per execution.
- Sequence: two tenant areas are read from the start; each matching TeamMember or AccessGrant is saved; then Member is saved. A failure part-way restarts both full scans. The checkpoint saved near line 125 is never used to resume, as the comment there says.
- Consequence: deprovision recovery and re-registration cost grows with tenant history, and the registration command depends on other owners' writes.
- Fix: a process or reactor that sends one command per relationship from a bounded member-scoped list, then one completion command.

**M11. AssignTeamMember can save three times in one execution.** NEW, high.
- Where: Handlers/AssignTeamMemberHandler.cs, pre-cleanup, assignment, then compensation in VerifyMemberEpisodeAsync (about 89-130).
- Rule: command-design, one save; reactor-design, compensation is a later reaction.
- Also: no handler checks that the team is active or refuses a guest for Administrators, although platform-access.md:316,321 requires both. AssignTeamRole and AssignRolePermission do not check that the team or role is active. The authorizer rechecks Team and Role activity, so assignments to a deleted team or role give no access but leave orphans. I did not trace whether a guest on Administrators is stopped elsewhere; treat that as UNCERTAIN.
- Fix: refuse while a prior episode's assignment is unresolved and let RetiredTeamAssignmentReactor close it; drop the inline compensation; add the two admission checks.

**M12. ReconcilePlatformPrimarySignal saves up to three times and turns every refusal into Pending.** NEW, high.
- Where: Processes/ReconcilePlatformPrimarySignalHandler.cs:35-59; Services/PlatformPrimaryParticipant.cs:54,71-72,120-121,171-180; unlimited attempts at AccessControlPortiaExtensions.cs:151.
- Sequence: save PlatformOperator, then the outcome on PrimaryPlatformOperators, then CompleteBootstrap. If the first owner refuses permanently, the result is still a transient Pending, retried without limit.
- Refutation tried: a moved target head is fenced correctly (PlatformPrimaryParticipant.cs:39-55), so this is a stall and not corruption.
- Fix: one receiver per owner; record a permanent refusal as a visible outcome.

**M13. One suspended tenant can block staff-status reevaluation for all tenants.** NEW, high.
- Where: Reactors/FirmStaffStatusReevaluationReactor.cs:55-74; Handlers/RecordDirectoryIndependenceReevaluationHandler.cs:159-161; Models/DirectoryReevaluationDiscovery.cs:69-127; src/Badger.Host/BadgerServiceCollectionExtensions.cs:1217-1224,1992.
- Rule: reactor-design, no loops over children, and isolate one target's failure.
- Sequence: the host's directory uses TenantRegistered as both its start and stop event, and start is tested first, so suspended and offboarding tenants stay listed (Tenant.IsActive is false for both, Tenant.cs:149-150). If such a tenant has an accepted engagement that needs a receipt, the command returns a transient Conflict, the reactor returns that failure, and attempts are unlimited. Later tenants and later status events wait.
- Cost: each event also reads all engagement events twice per tenant and hydrates every accepted engagement.
- Limit on harm: EngagementProfessionalAccess.cs:57 also compares the current staff revision, so a missing receipt does not by itself keep a changed staff member eligible.
- Fix: fan out one durable work item per tenant and engagement; define a settled outcome for a suspended tenant.

**M14. Reactors retry forever with no intervention path.** NEW, medium-high.
- Where: AccessControlPortiaExtensions.cs:151,153-161; src/Badger.Host/BadgerServiceCollectionExtensions.cs:1965,1992 (`FailureAttemptLimit = int.MaxValue`).
- Rule: reactor-design, required work that cannot finish needs an intervention state. Portia's default is ten attempts, then a fault.
- Consequence: a permanently refused or malformed event blocks that workload's checkpoint. I found no recorded intervention state in the reactors I read; alerting outside the code was not checked.
- Fix: keep the limit finite, or record an intervention outcome that an operator can resolve.

#### Major: queries and projections

**M15. Queries are served by hydration and event replay.** NEW, high.
- Where: Handlers/GetServiceEngagementAcceptanceHandler.cs:34; GetServiceEngagementAcceptanceHistoryHandler.cs:46-49; GetServiceEngagement and its history (Models/ServiceEngagementViews.cs:66,80-85); ListServiceEngagements (ServiceEngagementViews.cs:99-118: whole-area scan, hydrates each engagement, unpaged); GetClientIndependenceHistoryHandler.cs:74-103; GetClientIndependenceRulesHandler.cs:18-19; GetIndependenceRuleVersionsHandler.cs:18-19; Models/EngagementPersonalDecisionViews.cs:53-66; GetPrimaryOrgAdminsHandler.cs:11; GetSeparationOfDutiesWaiverHandler.cs:22; GetTeamMemberAccessHandler.cs:18,30,31.
- Rule: query-design, keep hydration in the write path. The three single-owner reads (primary admins, waiver, team member access) are cheap and lowest priority.
- Fix: feature-owned read models with paging, starting with ListServiceEngagements and the histories.

**M16. A missing projection row is returned as 404.** NEW, high.
- Where: Handlers/GetTeamHandler.cs:18-20; GetRoleHandler.cs:18-20; GetTenantMemberHandler.cs:25-29.
- Rule: query-design, which names this as a bad example.
- Sequence: define a team, then read it before the projector catches up; the API says it does not exist.
- Fix: compare the checkpoint with source evidence and return a retryable Unavailable when the model is behind.

**M17. PermissionProjection rewrites the tenant's whole permission graph on every event, and no production reader uses it.** NEW, high.
- Where: Authorizers/CassiePermissionAuthorizer.cs:23-60; the host binds it only as IPermissionProjection (BadgerServiceCollectionExtensions.cs:462-464).
- Rule: projector-design, update only the affected entries.
- Consequence: write cost grows with the tenant until it can exceed the transaction budget and stall the projector, for no reader.
- Fix: remove it, or reshape it into the member-scoped model that M3 needs.

#### Minor

- **m1. TenantManagerGuard is legacy that still runs.** KNOWN (platform-access.md:931 and PA-23/PA-27). AdministratorTransitionAdmission is registered (BadgerServiceCollectionExtensions.cs:858), but the only callers I found are `Historical*Handler` classes in test/Badger.TestSupport. The guard, receivers and six reactors remain. Its facts carry a `CurrentAuthority` state snapshot (TenantManagerGuard.cs:151-187), and its bootstrap scans the tenant (Models/TenantManagerGuardBootstrap.cs:55). Fix: retire it once stored history is confirmed drained.
- **m2. Uncapped cycles and names.** UNCERTAIN. Role renames and the TeamMember, TeamRole and RolePermission assign/remove cycles have no cap; Role and Team names have no length limit in the aggregate (Role.cs:96, Team.cs:87). A documented churn assumption or a request-level length check would settle it.
- **m3. Platform owners with uncapped low-churn cycles.** KNOWN: docs/proposed/reviews/access-policy-generation-design.md:12,27; reviews/platform-operator-primary-protocol.md:52; platform-access.md about 630.
- **m4. SeparationOfDutiesWaiver** has no text length cap in the aggregate, and the documented Revoke is missing.
- **m5. ProfessionalDutyFences.cs:52,71** dispatches a nested command from a claim handler (ProfessionalDutyChangeReceivers.cs:118), so one execution saves two owners. The abort path recovers a crash between them.
- **m6. Cleanup reactors loop over children with full tenant-area scans.** Reactors/RoleCleanupReactor.cs:60-85, TeamCleanupReactor.cs:59-71. TeamCleanup does not remove the deleted team's TeamRole assignments, which PA-19 requires. No access results.
- **m7. TenantRbacBootstrapReactor.cs:112-117** swallows every Conflict from DefineRole and DefineTeam without checking `IsTransient`. Downgraded: a lost append race is thrown, not returned (NativeOperationExecutor.cs:154; portia/src/Portia.Core/Requests/RequestBus.cs:94), and I found no transient Conflict in DefineRole. Fix: pass transient conflicts through.
- **m8. RetiredMemberGrantReactor.cs:27-29** throws on a member grant with no episode, with unlimited attempts. UNCERTAIN: I found no production registration for GrantAccessHandler or ProvisionGuestProgramAccessHandler, so only already stored grants matter. A check of stored AccessGrantIssued facts settles it.
- **m9. Reactors hydrate owners to decide.** FirmStaffRegistrationReactor.cs:44, FirmStaffStatusReevaluationReactor.cs:49, RetiredTeamAssignmentReactor.cs:23, RetiredMemberGrantReactor.cs:30. The receivers recheck.
- **m10. Facts duplicate envelope and stream data.** NEW, pervasive (event-design). Examples in src/Badger.Common/Features/AccessControl/Events: MemberSuspended.cs:8-11 (tenant, member, actor ID, display, time and also OperationProvenance), ServiceEngagementStaffAssigned.cs:20-24 (also Revision and Actor), TenantManagerSourceMutationAdmitted.cs:20-22 (owner stream, revision, state snapshot). Native facts also store `FirstResponse` and often `OperationResult`, which are references to the caller's response. MemberReinstated stores a derived affiliation (Member.cs:431). The response references support retry, so change them only together with the native operation design.
- **m11. Raw signed assertion in facts.** FirmProfessionalDutyDesignationRecorded.cs:16 stores the JWT (up to 16,384 characters, Rules/SignedFirmProfessionalDutyAssertionVerifier.cs:70-72), and authority reads verify it again. It is evidence, usable only on operator-authorized endpoints with a single-use claim. Consider moving it to the content store.
- **m12. ProfessionalDutyAuthorityReader.cs:47-54** treats temporarily unavailable content as "no designation", so an outage becomes a permanent Forbidden. Return a retryable outcome.
- **m13. Projectors hydrate and re-verify histories.** FirmStaffDirectoryProjector.cs:22 (Models/FirmStaffViews.cs:71-72) and FirmProfessionalDutyDirectoryProjector.cs:36-38 (Readers/ProfessionalDutyReader.cs:55-129). Work per event grows with the chain.
- **m14. AccessGrant projection is one blob per tenant.** Readers/FitzAccessGrantDirectory.cs:51-62,100-120. It is rewritten per event and fully loaded to return one grant. Growth is limited while no production path issues grants.
- **m15. Unbounded directory reads.** Cassie directory `search` drops LIMIT and filters in process (e.g. Readers/CassieRoleDirectoryReader.cs:82-98). FitzFirmStaffDirectory.cs:48-61 and FitzFirmProfessionalDutyDirectory.cs:39-53 load every row, unpaged.
- **m16. Unused read code with defects.** CassieTeamMemberDirectoryReader.cs:111-146 reads rows and checkpoint separately (no callers in src). I found no registration for GetMemberAccessHandler.cs and no binding for AccessGrantPermissionAuthorizer.cs, so the PORTIA212 rows for the former are not live paths. Delete the two unused classes and the unused reader method; the interfaces declared in AccessGrantPermissionAuthorizer.cs are in use.
- **m17. Tenants services save AccessControl owners.** PORTIA219 confirmed: src/Badger.Core/Features/Tenants/Services/PlatformOperatorBootstrap.cs:68,110,115 (several owners per tick; refusals at 72,86,93,97,101,113,117 return false and retry every two seconds with no log), PlatformOperatorOperations.cs:30,49 and PlatformPrimaryOperations.cs:48,55,86 (one save each, retry checks correct). Move them to AccessControl and surface bootstrap refusals.

#### Checked and found sound
NativeOperationExecutor retry ordering; source-use authorize/settle handlers; the engagement acceptance process, completion and rejection; the personal decision process order; practice reserve, commit and authorize; RegisterFirmStaff and SetFirmStaffStatus; RecordNonattestService; EvaluateClientIndependence; Suspend, Reinstate and Deprovision; DesignatePrimaryOrgAdmin; rule revision and ratification operations; Cassie directory projections (rows and checkpoint in one transaction).

### (c) Not read, or read only in part
- Handlers: some Settle*/Authorize* wrappers, MaterializeClientIndependencePreview, MaterializeEngagementManagementAcknowledgement, ApplyMemberRestoration, ApplyAdministratorAssignmentWithdrawal, ApplyNeutralAdministratorAssignmentMutation, AuthorizeEngagementPersonalDecision, part of CancelEngagementPersonalDecision, the List* directory handlers, ListAssignableFirmStaff.
- Processes: FirmStaffRegistrationReceivers after about line 227, EngagementAcceptanceEffects.
- Rules: signature verifiers (partial), AccessGrantProposalValidator, EngagementAcceptancePolicy.
- History/* except EventSourcedMemberAccessEligibility.
- Services: AccessAdmission*, CodePolicyAdmissionAuthority, ProfessionalAdvisoryReadAccess, PlatformOperatorExactSourceVerifier; Fitz actual-staff locator.
- Receiver authorizers and the IndependenceRule authorizers; CassieTeamRoleDirectoryReader.
- src/Badger.Common contracts: eight event files and a few commands were opened; the rest are inferred from the aggregates' raise and apply code.
- Tests, except those named above. Stored production history was not inspected.


---

## Portia audit: Tenants, UserIdentities, Workforce, FirmServices, Independence

Read-only source review. No build or test was run. Paths are relative to the repository root;
`T/`, `U/`, `W/`, `F/`, `I/` = `src/Badger.Core/Features/{Tenants,UserIdentities,Workforce,FirmServices,Independence}/`.
Totals: 0 Blocker, 17 Major, 24 Minor. UNCERTAIN items say what would settle them.
Severity follows portia-code-review. "CV-13" = docs/proposed/contexts/conventions.md plus docs/proposed/local-invariants.md, which accept a
small low-churn owner keeping its own history without an artificial cap.

### (a) Aggregates

| File | Invariant | Stream ID | Bound (count / size / replayed state) | Verdict |
|---|---|---|---|---|
| T/Aggregates/Tenant.cs | One organization, one lifecycle, one pending slug change | bdgrz/tenants/{id} | None on count; reason <=500; small state. V2 lifecycle appends no-ops | VIOLATION (m1), low churn |
| T/Aggregates/TenantSlug.cs | One slug has at most one owner, retired after surrender | bdgrz/tenant-slugs/{v5(slug)} | None: each losing tenant/operation appends a rejection | VIOLATION (M1) |
| T/Aggregates/TenantInvitation.cs | One offer, one accept/refuse outcome | {tenant}/tenant-invitations/{id} | At most 3 facts, terminal. Guest program manifest has no maximum | OK on count; UNCERTAIN on size (m23) |
| T/Aggregates/TenantInvitationMailboxClaim.cs | One current invitation per tenant mailbox | {tenant}/tenant-invitation-mailboxes/{v5(tenant,email)} | 2 facts per invitation cycle, no rollover; only holder replayed | UNCERTAIN (m24) |
| U/Aggregates/UserIdentity.cs | One provider subject belongs to one user | bdgrz/user-identities/{v5(provider,subject)} | Revocation terminal, but protect/settle pairs repeat and settle still appends afterwards. Sign-in audits use separate streams | VIOLATION, minor (m8) |
| U/Aggregates/EmailAddress.cs | One address belongs to one user once verified | bdgrz/email-addresses/{v5(address)} | None: every verification and recovery challenge is kept here | VIOLATION (M2) |
| U/Aggregates/IdentityRecovery.cs | One recovery: prepared, then completed or rejected | bdgrz/identity-recoveries/{challengeId} | At most 3 facts, terminal | OK |
| U/Aggregates/TenantIdentityProvider.cs | Enabled only after a successful test of the current credentials | {tenant}/tenant-identity-providers/{connectionId} | None before Disabled; audiences 16 x 500 | VIOLATION (M3, M4) |
| W/Aggregates/Person.cs | One person's details and links | {tenant}/people/{personId} | No terminal state; CV-13 accepts that. Values live in content, refs in events | OK on bound; event shape (m6) |
| W/Aggregates/ServiceIdentity.cs | One accountable owner, reviewed within a year, retired is final | {tenant}/service-identities/{id} | Retired terminal and enforced; text <=1000; review/enable cycles low churn (CV-13) | VIOLATION on retry (M5) |
| W/Aggregates/WorkRelationship.cs | One worker ID, one person, one status lifecycle | {tenant}/work-relationships/{v5(tenant,worker)} | Ended, but sponsor/date changes still append; reasons have no length cap | VIOLATION (M5, m2, m3) |
| W/Aggregates/WorkforceSourceObservation.cs | One source revision, one decision | {tenant}/workforce-source-observations/{v5(source)} | 2 facts; fact lengths checked | OK on bound; decision input (M12) |
| W/Aggregates/WorkforceObservationResolution.cs | One closure per observation | {tenant}/workforce-observation-resolutions/{id} | 1 fact; note <=1000 | OK (m4) |
| F/Aggregates/IndependenceRuleSet.cs | One version, drafted then ratified | platform/firm-independence-rule-set/{version} | Ratified terminal; draft revisions uncapped; 5 fixed kinds | OK under CV-13 (m9) |
| F/Aggregates/NonattestServiceRecord.cs | One service record, revisable until voided | {tenant}/firm-nonattest-service/{id} | Voided terminal; reason <=2000 | OK under CV-13 (m9) |
| F/Aggregates/PartnerDesignation.cs | One current designation per user and duty | platform/firm-partner-designation/{v5(user,duty)} | Designate/revoke cycle, low churn | OK under CV-13 (m9) |
| Independence | No aggregates in this feature | - | - | n/a |

FirmServices: I found no host registration of its handlers or of `IExaminationAttestEngagementReader` in `src`. Its findings are latent until wired.

### (b) Major findings

**M1. Losing tenants append to the contested slug stream.** T/Aggregates/TenantSlug.cs:120-131 and 145-156.
- Rule: aggregate-design, "two facts regardless of distinct losers or exact retries".
- Sequence: two registrations pass the advisory availability guard; each loser raises `TenantSlugRegistrationRejected`. A non-owner surrender raises `TenantSlugSurrenderRejected`. Second path: a tenant whose first slug was rejected changes slug; T/Aggregates/Tenant.cs:292-297 raises `TenantSlugChanged` with the rejected slug as OldSlug, and T/Reactors/TenantRegistrationReactor.cs:73-76 sends a surrender for it, appending to the other tenant's slug.
- Consequence: a popular or reserved slug grows with every loser, including after retirement.
- Fix: return the typed refusal from the committed winner and record the denial on the losing tenant; do not surrender a slug that was never confirmed.
- KNOWN in part: docs/proposed/contexts/platform-access.md (TenantSlug, PA-16) chooses a denial fact. The mistaken surrender is NEW. Confidence high.

**M2. EmailAddress owns every challenge, and an anonymous caller can grow it.** U/Aggregates/EmailAddress.cs:198-215 (no outstanding-challenge check), 234-255; U/Handlers/IssueEmailChallengeHandler.cs:53; U/Handlers/StartIdentityRecoveryHandler.cs:76-118; src/Badger.Host/BadgerServiceCollectionExtensions.cs:2075 (`AllowAnonymous<StartIdentityRecovery>`).
- Rule: aggregate-design, independent lifecycles get separate owners; bounded history.
- Sequence: (1) the owner of an unverified address sends any number of new challenge IDs, each appending a fact and starting an email. (2) Anyone who knows a verified address starts recovery again after each 15-minute expiry, or at once when the prior delivery failed.
- Consequence: unlimited stream growth and outgoing email. Each hydration also re-reads the whole stream (m17), so sign-up and recovery for that address slow down.
- Fix: give each challenge its own stream keyed by ChallengeId; keep owner, verified and a current-challenge slot on EmailAddress; refuse a new verification challenge while one is outstanding; rate-limit both routes.
- KNOWN for ownership (platform-access.md, "EmailAddress (also owns the recovery challenge)"); the missing bound is NEW. Confidence high for the code. I found no rate limiter in `src`; an edge gateway limit would reduce the exposure, not the growth rule.

**M3. Tests and rotations accumulate on the identity-provider stream.** U/Aggregates/TenantIdentityProvider.cs:252, 284, 315; comment 55-60.
- Rule: aggregate-design, bounded history and independent lifecycles.
- Sequence: request test, record result, repeat. Each pass adds two facts until Disabled.
- Consequence: no lifetime bound. The comment says test history "is not retained here", but all three methods raise events on this stream; only replayed state is compact.
- Fix: a stream per test, with the connection recording only the accepted result for the current credential epoch.
- NEW; the code comment deliberately accepts no ceiling. Confidence high. Growth is limited today by M4.

**M4. An identity-provider test stays pending forever.** U/Aggregates/TenantIdentityProvider.cs:235-236, 366; route at src/Badger.Host.Api/Program.cs:2585.
- Rule: validation-authority and reactor-design, a pending participant outcome needs completion, recovery or intervention.
- Sequence: an administrator calls the public test route; `TenantIdentityProviderTestRequested` commits. I found no reactor or worker in `src` that consumes it or sends `RecordTenantIdentityProviderTestResult`, and there is no expiry.
- Consequence: every later test is refused as "already pending". Only credential rotation or disabling clears it, so the connection cannot be enabled through tests.
- Fix: add the worker and a timeout/unknown outcome, or remove the route until then.
- NEW (platform-access.md defers the design to F1-06 but not this live route). Confidence high, unless the worker lives in another repository.

**M5. A lost reply cannot be recovered for 14 workforce commands.** W/Aggregates/ServiceIdentity.cs:146-244 (ChangeOwner, ChangePurpose, Review, Disable, Enable, Retire) and W/Aggregates/WorkRelationship.cs:175-310 (Start, StartLeave, EndLeave, End, ChangeManager, ChangeDepartment, ChangeSponsor, CorrectDates).
- Rule: command-design, look up the operation ID in committed facts and confirm the original actor and intent.
- Sequence: the command commits, the reply is lost, the client repeats the same request. The commands and events carry no operation ID, and the revision check runs first.
- Consequence: the exact retry gets a stale-revision conflict, and the caller cannot tell its own success from someone else's change.
- Fix: add CommandId to each command and fact, and decide the receipt before the revision, as Person already does.
- NEW. Confidence high.

**M6. Accepting an invitation runs a saga inside one command.** T/Handlers/AcceptTenantInvitationHandler.cs:134 (nested `RegisterMember`, PORTIA221), 150, 165, 177, 203, 217.
- Rule: command-design, at most one aggregate save per execution; dispatch the next owner from a reactor.
- Sequence: reserve acceptance, register the member, record the acceptance, release the mailbox: up to four commits. If the process dies after the first or second, no reactor handles `TenantInvitationAcceptanceStarted`.
- Consequence: the invitation stays reserved, possibly with a live member, until the same person retries. The handler also passes a hand-built system actor (line 132) from a user request.
- Fix: commit the reservation only; let a reactor send RegisterMember and record the outcome and release.
- KNOWN: docs/proposed/reviews/tenant-domain-streamlining.md. Confidence high.

**M7. Inviting saves two aggregates, and the lease can expire between them.** T/Services/TenantInvitationAdmission.cs:102 and 117; lease in T/Services/TenantInvitationMailboxes.cs:54, 117-118.
- Rule: command-design, one save; validation-authority, recheck authority at commit.
- Sequence: A claims the mailbox and stalls past the 5-minute lease; B supersedes the claim and publishes; A then publishes, because `Invite` does not verify it still holds the claim.
- Consequence: two acceptable offers for one mailbox. A crash between saves only blocks the mailbox until the lease ends.
- Fix: publish the invitation from a reactor on the claim fact, with the claim generation as the fence; refuse acceptance when the claim names another invitation.
- KNOWN for the two-step coordination (platform-access.md:271 area); the lease race is NEW. Confidence high on the saves, medium on the race being hit.

**M8. Linking a member to a person saves three times in one command.** W/Services/PersonMemberLinks.cs:52 (Member), 80 (Person), 86 and 136 (Member); unlink at 109 and 115.
- Rule: command-design, one save per execution, including saves through helpers. The analyzer missed this.
- Sequence: admit on Member, link on Person, confirm on Member. W/Reactors/PersonMemberLinkAdmissionReactor.cs and PersonMemberLinkConclusionReactor.cs already perform the later two steps.
- Consequence: recoverable, because the reactors finish after a crash. But a failure after the admission returns an error for work that will still complete, and two paths race on the same facts.
- Fix: stop after the Member admission (Person unlink for unlink), return accepted/pending, and leave the rest to the reactors.
- NEW. Confidence high.

**M9. An ambiguous SMTP failure is recorded as a definite rejection.** T/Services/SmtpTenantInvitationDelivery.cs:75-78; T/Handlers/SendTenantInvitationHandler.cs:173-176; T/Services/TenantInvitationMailboxes.cs:121-122.
- Rule: validation-authority, "a timeout or missing reply is not evidence that the participant accepted or refused".
- Sequence: the relay accepts the message, then the connection drops. The adapter throws a generic exception, the handler stores `Rejected`, and the mailbox counts as unusable, so a second invitation replaces the holder.
- Consequence: the first token, already delivered, still works; `TenantInvitation.PrepareAccept` does not check the mailbox holder. One mailbox has two live offers.
- Fix: classify as U/Services/SmtpEmailChallengeDelivery.cs:115-127 does, where only a 4xx/5xx reply is definite and the rest is Unknown.
- NEW. Confidence high. The Portia mail adapter maps this correctly.

**M10. Tenant activation is abandoned with only a log line.** T/Rules/TenantActivationPolicy.cs:112-118.
- Rule: reactor-design, do not advance the checkpoint while required work is incomplete; record a durable intervention.
- Sequence: 20 permanent failures counted in an in-memory dictionary, then `Result.Success`.
- Consequence: the checkpoint moves on and the tenant stays inactive with nothing for an operator to query. A restart resets the count.
- Fix: record an activation-blocked fact or intervention row before advancing, with an operator retry command.
- KNOWN as a deliberate choice in the code comment (#430), not as a documented gap. Confidence high.

**M11. Email reservation treats a transient conflict as final.** U/Reactors/EmailReservationReactor.cs:50-52.
- Rule: reactor-design, never swallow an unresolved outcome.
- Sequence: another command changes the address stream between the handler's first read and its append. U/Models/IdentityOwnerPreparationCut.cs returns `Conflict` with `isTransient: true`. The reactor tests only `Kind != Conflict` and returns Success.
- Consequence: the checkpoint advances and the new user's email is never reserved automatically. The user can still reserve it by hand.
- Fix: return the failure when `Error.IsTransient`; treat only the "owned by another user" refusal as terminal, and record it.
- NEW. Confidence high on the path; the window is small.

**M12. An HRIS acceptance commits from an advisory read.** W/Handlers/ReconcileWorkforceSourceObservationHandler.cs:42-50; W/Aggregates/WorkforceSourceObservation.cs:116-135.
- Rule: validation-authority, an advisory read never completes another owner's decision.
- Sequence: the handler reads the target revision, someone edits the target, then "accepted" commits against the old revision.
- Consequence: a final acceptance for a state that no longer exists. Reads expose it, since the view compares the accepted revision with the current one, but an older source revision can also be accepted.
- Fix: use the source-record admission authority and a pending state.
- KNOWN: docs/proposed/contexts/workforce-assurance.md, WorkforceSourceObservation ("a stale read cannot do so", WF-08). Confidence high.

**M13. Missing or lagging rows are reported as definite absence.** T/Handlers/GetTenantHandler.cs:42-44; U/Handlers/GetEmailAddressHandler.cs:29-33; W/Handlers/GetWorkforceRosterSnapshotAsOfHandler.cs:38-52.
- Rule: query-design, 404 only with confirmed absence, otherwise retryable Unavailable.
- Sequence: read immediately after the write, before the projector catches up. The roster handler can also return an older snapshot with no freshness signal, and pages through all snapshots to find one.
- Consequence: clients may recreate the record or use the wrong snapshot. GetTenant also joins a projected row to a hydrated revision from a different moment.
- Fix: check the checkpoint (or source) before returning 404; project the revision; index snapshots by frozen time.
- NEW. Confidence high.

**M14. Listing my tenants scans every active tenant.** T/Handlers/ListMyTenantsHandler.cs:95-154.
- Rule: query-design, bounded scans; no aggregate hydration.
- Sequence: each page collects and sorts all active tenant IDs, reads membership per tenant, then hydrates Member up to twice and PrimaryOrgAdmins for matches.
- Consequence: cost grows with the platform, not with the user.
- Fix: a user-to-tenant read model keyed by user.
- NEW; the comment explains only the ordering and the final freshness check. Confidence high.

**M15. Every membership list rewrites the index.** T/Readers/FitzTenantMembershipDirectoryReader.cs:198-214.
- Rule: projector-design, rows change with the checkpoint; query-design, bounded reads.
- Sequence: `ListAsync` runs the full `by_user` backfill, 200 rows per durable transaction, before each read.
- Consequence: a read does unbounded writes outside the projector and can contend with it.
- Fix: run the backfill once as a migration, or rebuild under a new projection version.
- NEW; the comment calls it idempotent. Confidence high.

**M16. The independence gate is an advisory read over a full tenant replay (latent).** F/Readers/ExaminationAttestEngagementReader.cs:40-91; F/Readers/NonattestServiceRecordReader.cs:12-37.
- Rule: validation-authority and query-design (no unbounded replay).
- Sequence: the reader finds no impairing service, an impairing service commits, then the examination proceeds.
- Consequence: an impaired examination can be accepted; each check replays all service events and hydrates each record.
- Fix: an authoritative admission that orders service changes against acceptance, plus a projected service list.
- KNOWN: docs/proposed/reviews/firm-services-boundaries.md, contexts/firm-services.md (FS-10). Confidence high on the code; not reachable until registered.

**M17. A failing recovery notice retries forever.** U/Handlers/SendIdentityRecoveryNoticeHandler.cs:72-76; src/Badger.Core/Features/Processes/Processes/ProcessDriver.cs (transient branch, no attempt limit).
- Rule: reactor-design, unknown external effects need an intervention path.
- Sequence: a permanent failure such as a rejected recipient or bad configuration is caught by `catch (Exception)` and returned as transient.
- Consequence: the process never finishes or quarantines, the security notice never arrives and nobody is alerted. After an ambiguous success over SMTP, it can also send the notice repeatedly.
- Fix: use the certainty already carried by `EmailChallengeDeliveryException`; cap attempts, then quarantine.
- NEW. Confidence high.

### (b) Minor findings

- **m1** T/Aggregates/Tenant.cs:392-437. Suspend on suspended, Reactivate on active and Offboard on offboarding each append a new fact. Contradicts platform-access.md ("Repeating the current state is a no-op"). Operator-only and revision-fenced, hence Minor. Deliberate per the code comment. Fix: return the current outcome without a fact.
- **m2** W/Aggregates/WorkRelationship.cs:276-310. `ChangeSponsor` and `CorrectDates` still append after Ended. KNOWN: the command table in workforce-assurance.md does not exclude it. Fix: refuse sponsor changes after end; keep corrections if intended.
- **m3** Same file: `End` reason, `CorrectDates` reason and the registration `EmploymentStatusReason` have no length limit, while observed facts cap the last at 1000. I found no API cap. Fix: cap at 1000.
- **m4** Retries confirm a different actor: W/Aggregates/ServiceIdentity.cs:132, WorkRelationship.cs:161, WorkforceSourceObservation.cs:104-105 and 125-129, WorkforceObservationResolution.cs:59-62. Rule: command-design, original actor and intent. NEW.
- **m5** Advisory check before retry lookup: W/Handlers/RecordServiceIdentityHandler.cs:23-26 (a retry fails once the owning team is deactivated) and F/Handlers/DesignatePartnerHandler.cs:19-21 (a retry fails once the staff member is inactive). Fix: look up the receipt first. NEW.
- **m6** Person facts carry a whole `PersonHeader` (revision, values digest, last actor and time), two content refs and a `Changed` flag. Rule: event-design, no mutable snapshots or derived values. Legacy `*Revised` events in Person, ServiceIdentity and WorkRelationship are full snapshots too. Fix for new versions: carry only the change.
- **m7** Payloads repeat envelope metadata. Tenants: aggregate ID, CommandId beside `Operation.LogicalId`, actor and time; `TenantInvitationAccepted` copies the offer terms. UserIdentities: `Owner`, `Revision`, actor and time beside `Operation`. Workforce: aggregate ID, revision, actor, time, and the previous owner. FirmServices: `FirmServiceReceipt`. Rule: event-design. One group; fix only in new event versions.
- **m8** U/Aggregates/UserIdentity.cs:350-359. `Settle` appends for a slot that was never protected and after revocation; protect/settle pairs have no lifetime cap. Each needs an email-proved recovery, so growth is slow. The fence is deliberate per the comment.
- **m9** F/Aggregates/{IndependenceRuleSet:16,NonattestServiceRecord:17,PartnerDesignation:15}.cs keep every command ID in replayed state, although the selected receipt already answers retries.
- **m10** The same three return success for a no-op without recording the command ID, so a retry after a later change conflicts instead of confirming.
- **m11** T/Reactors/TenantInvitationReactor.cs:94-95 returns Success on a live-episode conflict after acceptance and records no compensation. Reachable only for older acceptances without a reservation.
- **m12** An Unknown invitation delivery is terminal: the mailbox stays blocked until the 7-day expiry, with no intervention item. platform-access.md lists RevokeInvitation, but no such command exists.
- **m13** UNCERTAIN. T/Aggregates/Tenant.cs:358-365 allows a surrender while a slug change is pending. If its confirmation arrives first, `TenantSlugChanged` has a null OldSlug and T/Reactors/TenantRegistrationReactor.cs:73 sends an invalid surrender. That reactor uses one checkpoint for all tenants, so one permanent failure stalls them all. Settled by cross-stream ordering guarantees and by whether `RequestTenantSlugSurrender` is exposed; I found only its handler.
- **m14** Aggregate hydration in queries (PORTIA212, confirmed): GetPlatformOperatorState, GetTenantProvisioningStatus, ResolveMyTenantSlug; GetEmailChallengeStatus, GetIdentityRecoveryOptions; GetPerson, GetServiceIdentity, GetWorkRelationship, GetWorkforceSourceObservation, PreviewWorkforceSourceObservation, both roster snapshot reads; GetNonattestServiceRecord, its Revision query, GetActiveIndependenceRuleSet. Many do it on purpose for freshness or evidence of absence. Fix: projected revision plus checkpoint. The TenantSelfServiceActivation and TenantSlugActivation reactor rows are reaction preflights whose only fault is M10.
- **m15** Raw event replay in request paths (PORTIA220). Real: T/Models/MemberPresentationEnrichment.cs:55 (plus every email per member at 95-103) and W/Services/PersonMemberLinks.cs:148 (scans from offset 0). Weaker: the six Workforce `*ReadConsistency`/resolution rows read at most one event past the checkpoint as a freshness probe, so they are bounded.
- **m16** Tenants commits AccessControl aggregates (PORTIA219): T/Services/PlatformOperatorBootstrap.cs:68,110,115, PlatformOperatorOperations.cs:30,49, PlatformPrimaryOperations.cs:48,55,86. Misplaced ownership; bootstrap also bypasses the request bus and scans a full stream (128).
- **m17** Identity and person hydration replays each stream at least twice (U/Readers/IdentityOwnerAggregateReader.cs:24-33, W/Readers/PersonAggregateReader.cs:23-28). W/Readers/CassiePersonDirectory.cs:56 does this for every projected person event, so a rebuild is quadratic per person. Rule: projector-design, bounded work.
- **m18** W/Handlers/ListPeopleHandler.cs:64-70 hydrates and replays each person on the page (up to 200).
- **m19** W/Services/WorkforceRosterReconciler.cs:58 refuses tenants with more than 500 people, relationships or members, so reconciliation stops working there. W/Handlers/ResolveWorkforceObservationHandler.cs:64 also runs that full evaluation inside a command.
- **m20** F/Readers/IndependenceRuleSetReader.cs:12-19 hydrates every version from 1 to find the active one. Latent.
- **m21** I/Services/SeparationOfDutiesWaiverProofResolver.cs:88-91 catches `SourceFactVerificationException`, the base of `SourceFactUnavailableException`, so a lagging source becomes a permanent Forbidden. Fix: return a transient failure for Unavailable.
- **m22** U/Services/UserIdentityContinuation.cs:38 and 49 execute the same identity twice in one command. The second writes only an audit, but the two are not atomic.
- **m23** UNCERTAIN. T/Aggregates/TenantInvitation.cs `PrepareInvite` sets no maximum on guest programs. The list is in external content, so the event stays small; a request-size limit would settle it. Related: docs/proposed/reviews/platform-evidence-boundaries-review.md.
- **m24** UNCERTAIN. T/Aggregates/TenantInvitationMailboxClaim.cs claim/release cycles have no rollover. Expected re-invitations per address would settle it; CV-13 probably covers it.

### Checked and refuted

- Sign-in audits do not grow the UserIdentity stream; Portia writes them to a separate session stream.
- Retry ordering is sound for everything using `NativeOperationExecutor` (Person, invitations, slugs, email, identity providers).
- Email challenge delivery handles ambiguity correctly: attempts are capped at 5 and unknown outcomes are closed before a resend.
- Identity recovery spans three owners through separate receivers, each with one save and a durable fact.
- The sponsor and service-identity owner checks are advisory, but later loss shows as unsponsored or unowned work (WF-06, CV-05).
- Independence rule-set predecessor reads are safe because a ratified version cannot change.

### (c) Not read

- `src/Badger.Common` files in scope: I read the events and the commands needed for findings, not every query, model and contract.
- W/History/PersonHistory.cs; `U/Authorizers` other than IdentityRecoveryAuthorizer; U/Models/IdentityRecoverySourceFacts.cs and the projection schema files.
- PopulationSnapshotFreezer, which the roster freeze and amend handlers call (another feature).
- Other features' owners called from here (Member, PrimaryOrgAdmins, PlatformOperator, PopulationSnapshot), except where a call site required it.
- Process framework: FitzKvProcessRecordStore and StageTargeting.
- Tests: not systematically searched for coverage, so no missing-test findings are claimed. Parts of platform-access.md, workforce-assurance.md and firm-services.md were searched, not read in full.


---

## Portia audit: Applications, TechnologyInventory, NamedRecords, Boundaries, Programs, and shared process machinery

Read-only, from source. No build or test was run. Paths are under `src/Badger.Core/Features/` unless they start with `src/` or `docs/`.
Severity follows portia-code-review. KNOWN means a project doc records the gap or the rule it breaks; the doc is named. "Latent" means no API or MCP host maps the command today.

Counts: 0 Blocker, 20 Major (2 of them wholly latent), 18 Minor, 2 UNCERTAIN.

### What the shared machinery guarantees

**NativeOperations** (`NativeOperations/Models/NativeOperationExecutor.cs`). For one owner stream it hydrates, looks up the operation ID on that owner, prepares, freezes the first response, then looks up the ID again inside `IAggregateExecutor` and commits once. Same ID with same intent and actor replays the original response; changed intent conflicts. It makes 4 attempts on a stream conflict and rechecks for a winner after any refusal. An append with unknown outcome surfaces as an error, and a same-ID retry reconciles it.
Where it falls short:
- It only protects work done inside it. Checks a handler makes before calling it run before the replay lookup (M8, M10, M11).
- It covers one save. Callers can still call it after another save (M8).
- Response content is written before the append, so lost races and some refusals leave orphan content (m8).
- Success returned without a fact leaves no retry evidence (m6).
- It does not bound history. Every accepted operation adds a fact, including no-ops (m1).

**Processes** (`Processes/Processes/ProcessDriver.cs`, `ProcessSweep.cs`, `ProcessRootReaction.cs`). A durable record is written before the reactor checkpoint advances. Steps have deterministic command IDs, so redelivery converges. `Rejected` starts the abort path and then the settle/release stages. Lost optimistic races are transient in Portia's RequestBus, so they do not quarantine.
Where it falls short: quarantine has no way out and transient retries have no cap (M1); a null receiver counts as done (m10); targets and facts live in one record rewritten at every step (m9).

**Kernel, Versioning**: no violation found.

### (a) Aggregates

| Aggregate (file) | Invariant | Stream ID | Bound | Verdict |
|---|---|---|---|---|
| DeclaredApplication (`Applications/Aggregates/DeclaredApplication*.cs`) | Application content, revision and final retirement | `{tenant}/applications/{id}` | None: also holds a relationship roster and a hold per import batch | VIOLATION M2 |
| ApplicationRelationship (`Applications/Aggregates/ApplicationRelationship.cs`) | One directed relationship | `{tenant}/application-relationships/{id}` | One event | OK, but nothing in production constructs it (m17) |
| DeclaredSystemInstance | One instance: owner app, content, retirement | `{tenant}/system-instances/{id}` | Own low-churn edits, then terminal | OK (provider-key uniqueness missing, KNOWN AI-03) |
| SystemInstanceAccessReviewScope | Ordered scope decisions for one instance | per instance | Own low-churn decisions | OK on boundary; date rule m4 |
| ApplicationImportSource | One active import per source and namespace | `{tenant}/application_import_sources/{v5(source,namespace)}` | None: 2+ facts per batch forever | VIOLATION M3 |
| ApplicationImportBatch | One import batch lifecycle | `{tenant}/application_imports/{batchId}` | None before seal: a fact per row correlation, repeatable | VIOLATION M4 |
| TechnologyComponent | Component content and final retirement | `TechnologyInventoryStreams.Address` | Own edits, then terminal | OK (no-op facts m1) |
| InformationAsset | Asset content, classification, retirement | same | Own edits, then terminal | OK (no-op facts m1) |
| DataFlow | Versioned flow with 1..* assets | same | Event size and state unbounded | VIOLATION M5 |
| Location (over NamedRecord) | One pending change; revision | `InventoryRegisters.LocationAddress` | No terminal state in practice | VIOLATION M6 |
| OperationalProcess (over NamedRecord) | same | `InventoryRegisters.OperationalProcessAddress` | same | VIOLATION M6 |
| LocationNameClaim, OperationalProcessNameClaim (over NameClaim) | One holder per normalized name | per tenant and name | Claim/release cycle has no limit | UNCERTAIN U1 |
| ComplianceProgram (`Programs/Aggregates/ComplianceProgram.cs`) | Program identity, plan, edition, stage | `{tenant}/programs/{id}` | Own edits; no-op facts and creation fences have no limit | UNCERTAIN U2 (see M8, m1) |
| ClientService | One service lifecycle | per service | Own edits, then terminal | OK |
| ProgramRollover | Rollover proposal and decisions | `{tenant}/program-rollovers/{id}` | Whole-state event snapshots | VIOLATION M7 |
| SystemBoundary (`Boundaries/Aggregates/SystemBoundary.cs`) | Draft, review, approval of a boundary | `{tenant}/boundaries/{id}` | None: authors, assignments, constraints, repeat reviews | VIOLATION M9 |

### (b) Findings

#### Major

**M1. Quarantined processes have no recovery path, and transient retries never stop.** NEW, high confidence.
- Where: `Processes/Processes/ProcessDriver.cs:126,146,172` (quarantine), `:111-117,139-151` (retry); `ProcessRecord.cs:87` treats Quarantined as terminal.
- Rule: validation-authority and reactor-design: unknown or refused effects must be visible for intervention; attempts must be bounded.
- Sequence: a receiver returns a permanent error, or rejects while aborting. The record becomes Quarantined and leaves the due index. A search of `src` found no code that lists, alerts on, or repairs `ProcessState.Quarantined`. A transient error retries on a fixed delay with `Attempts` counted but never checked.
- Consequence: holds stay forever in every feature that uses the driver. In scope: a NamedRecord `_pending` change blocks all later changes, an import source stays claimed, and an application stays held.
- Fix: add an operator list and an audited resume/abort command for quarantined records, and escalate after N transient attempts.

**M2. DeclaredApplication holds three lifecycles in one stream.** Relationships KNOWN (AI-05), imports KNOWN (AI-06) in `docs/proposed/contexts/application-inventory.md`; high confidence.
- Where: `DeclaredApplication.Successors.cs:50-131` (record/remove cycle), `DeclaredApplication.Relationships.cs:113-185`, `DeclaredApplication.ImportEffects.cs:62,145-162,206-235`.
- Rule: aggregate-design: independent lifecycles get their own streams; a cycle needs a limit. CV-13: a parent is not a roster.
- Sequence: RecordRelationship then RemoveRelationship on the same tuple can repeat without limit, and removed entries stay in `_relationships`. Each import batch adds at least three facts and an `_importHolds` entry that is never pruned.
- Consequence: history and replayed state grow with relationships and batches, and unrelated commands contend on one stream.
- Fix: move relationships to the existing `ApplicationRelationship` owner with a per-episode ID. Move each import hold to an owner keyed by application and batch.

**M3. ApplicationImportSource grows for the life of the source.** KNOWN (AI-06 defers imports), high confidence.
- Where: `Applications/Aggregates/ApplicationImportSource.cs:208` (all facts raised here).
- Rule: aggregate-design: bound event count.
- Sequence: every batch claims and settles the same source stream, and nothing ends the stream.
- Fix: one claim stream per source generation, with a bounded pointer to the current one.

**M4. ApplicationImportBatch is a per-row ledger.** KNOWN in principle (CV-13, AI-06), high confidence.
- Where: `Applications/Aggregates/ApplicationImportBatch.cs:517`; staged content is capped at 8 MiB (`Applications/Handlers/StageApplicationImportHandler.cs:110`), but rows are not capped.
- Rule: aggregate-design: bounded history; CV-13: no per-child ledger on the parent.
- Sequence: until the plan is sealed, each row can be correlated again and the proposal resealed any number of times. All rows share one expected revision.
- Consequence: history is rows times corrections, and editors of different rows conflict.
- Fix: one owner per row (batch + row ID); seal against an authoritative cut; cap rows per batch.

**M5. DataFlow embeds an unlimited asset list in every event.** KNOWN (`docs/proposed/contexts/technology-and-information-inventory.md`, "DataFlow ... under qualification"), high confidence.
- Where: `TechnologyInventory/Aggregates/DataFlow.cs:52,74-81`; `TechnologyInventory/Rules/TechnologyInventoryRules.cs:154-157` has no upper bound.
- Rule: event-design: no unbounded lists; aggregate-design: bounded event size.
- Fix: the doc leaves the split undecided. Until then, add a hard cap on asset IDs.

**M6. Retired locations and operational processes can be edited and reactivated.** Rule KNOWN (TI-03, "Retirement is final for all inventory records"); the gap itself is NEW. High confidence.
- Where: `TechnologyInventory/Rules/InventoryRegisterRules.cs:80-83` only checks that lifecycle is `active` or `retired`; `NamedRecords/Aggregates/NamedRecord.cs:100-113` has no terminal check. `TechnologyInventory/Processes/LocationNameChangeProcess.cs:50` explicitly supports editing a retired location.
- Rule: aggregate-design: no appends after the terminal state.
- Sequence: revise to `retired`, then revise to `active`; repeat.
- Consequence: a final state is not final, and the stream has no end.
- Fix: refuse any change whose current applied content is retired, after the retry lookup.

**M7. ProgramRollover stores its whole state in each event and is still live.** KNOWN (PS-02 in `docs/proposed/contexts/program-and-scope.md`: moved to Examinations, not carried forward), high confidence.
- Where: `Programs/Aggregates/ProgramRollover.cs:59-62,267-280`; routes at `src/Badger.Host.Api/Program.cs:2806,2810`.
- Rule: event-design: no mutable state snapshots; aggregate-design: bounded size.
- Fix: unmap the routes and retire the aggregate.

**M8. CreateProgram saves the aggregate twice, and refuses before looking up the retry.** NEW, high confidence.
- Where: `Programs/Services/ProgramOperations.cs:187` (fence save) then `:204` (create save). Admission runs at `:136-138`.
- Rule: command-design: at most one save per execution; the operation-ID lookup comes before refusals.
- Sequence 1: the fence commits, then the create fails or its reply is lost. The next call fences again. Every failed attempt adds a fact.
- Sequence 2: a criteria selection (`AdmitProgramSelectionAsync`) has committed but the reply was lost. On retry the admission source is unavailable, so the caller gets a refusal and not the original result.
- Evidence against: `docs/proposed/reviews/program-creation-criteria-design.md` ("Resolving a possibly in-flight creation") justifies a fence, and requires current authorization before a replay is disclosed. But it calls for the fence only when an earlier outcome is unknown, and says retries must not append repeated fences. The code fences on every first create. Its context doc also lists the fence as a separate recovery command.
- Fix: create directly at position zero; move the fence to its own recovery command, used only after an unknown outcome. Keep the authorization check, but look up the operation before admission is re-evidenced.

**M9. SystemBoundary has no bound on state or reviews.** Roster and assignments KNOWN (PS-07; `docs/proposed/reviews/program-boundaries.md` records the collection-bearing authority). Repeat reviews NEW. High confidence.
- Where: `Boundaries/Aggregates/SystemBoundary.cs:326-354` (`DraftAuthorMemberIds`, `Assignments`, `DecisionConstraints`), `:245-256` (review); `Boundaries/Rules/BoundaryRules.cs`, method `Review`, has no already-reviewed check.
- Rule: aggregate-design: bounded state; a repeating command needs a limit.
- Sequence: a reviewer sends `accept` or `request_changes` with a new decision ID on the same draft revision, repeatedly. Each appends a fact and a constraint.
- Fix: one review outcome per draft revision and reviewer; move assignments to their own owner (PS-07). The author roster needs the product decision named in the review doc.

**M10. A program can have many boundaries through the live route.** KNOWN rule (PS-01: one boundary per program, keyed by program), high confidence.
- Where: `Boundaries/Handlers/CreateBoundaryHandler.cs:22-33` uses the caller's `BoundaryId`; mapped at `src/Badger.Host.Api/Program.cs:2348` and `src/Badger.Host.Mcp/Host/Mcp/Program.cs:349`. `DraftBoundary`, which keys by program, has no route.
- Rule: aggregate-design: the stream identity must enforce the invariant.
- Consequence: two approved boundaries for one program. I rated this Major because the doc is a target design; if PS-01 is already binding, treat it as a Blocker.
- Fix: route creation to the program-keyed stream.

**M11. Relationship commands refuse exact retries.** Feature KNOWN for removal (AI-05); the defect is NEW. High confidence.
- Where: `Applications/Handlers/RecordApplicationRelationshipHandler.cs:45-71`, `Applications/Handlers/RemoveGovernedApplicationRelationshipHandler.cs:41-54`, `Applications/Commands/AddApplicationRelationshipHandler.cs`, `Applications/Commands/RemoveApplicationRelationshipHandler.cs`. Routes: `src/Badger.Host.Api/Program.cs:2071,2079,2126,2132`. MCP marks Record, Remove and RemoveGoverned `.Idempotent()` (`src/Badger.Host.Mcp/Host/Mcp/Program.cs:243-245`).
- Rule: command-design: look up the operation on the hydrated owner before current-state refusals; bind actor and intent.
- Sequence: Record commits, the reply is lost, the target is then retired or revised, and the retry gets a Conflict. None of the four carries an operation ID. Re-adding a removed tuple through Add returns success with state `removed` (`DeclaredApplication.Relationships.cs:85-100`) and adds nothing.
- Also `Applications/Commands/ApproveApplicationSuccessorHandler.cs:63-81`: same fault, currently unreachable (see m16).
- Fix: use `NativeOperationExecutor` with a command ID, or remove the feature.

**M12. Rollover propose, revise and approve refuse exact retries.** Feature KNOWN for removal (PS-02); defect NEW, high confidence.
- Where: `Programs/Handlers/ProposeProgramRolloverHandler.cs:63-84`, `Programs/Handlers/ApproveProgramRolloverHandler.cs:49-62`, `Programs/Aggregates/ProgramRollover.cs:131-132`.
- Sequence: the revise commits, the reply is lost, and the retry meets a stale-version conflict.
- Fix: as M7.

**M13. Retirement and instance declaration rely on advisory reads, with no pending state or repair.** KNOWN (AI-01, AI-02, AI-07, AI-08; `docs/proposed/reviews/inventory-boundaries.md`), high confidence.
- Where: `Applications/Handlers/RetireApplicationHandler.cs:75-102`: without a merge target there is no active-instance check at all. `Applications/Handlers/DeclareSystemInstanceHandler.cs:74-85`: the application's active state is read, then the instance commits on another stream.
- Rule: validation-authority: an advisory read cannot complete an operation.
- Sequence: an application with active instances is retired; or an instance is declared while its application retires.
- Consequence: active instances under a retired application can drop out of review, which AI-02 exists to prevent.
- Fix: needs the open AI-01/02 decision. In the meantime refuse on known active instances and show orphaned active instances as a gap.

**M14. The import process turns permanent refusals into endless retries.** NEW, high confidence.
- Where: `Applications/Processes/ApplicationImportExecutionProcess.cs:116-119,199-201,223-226,265-268,279-282`.
- Rule: reactor-design: do not swallow refusals.
- Sequence: `ExecuteApplicationImport` is permanently refused, or the frozen plan fails its integrity check. Both become `SourceFactVerificationException`, which the driver always treats as transient.
- Consequence: the batch never finishes, never aborts, and its holds stay.
- Fix: keep `IsTransient`; only retry `ImmutableContentUnavailableException`; send permanent refusals to the abort path.

**M15. Canonical boundary events have no projector.** Latent, NEW, high confidence.
- Where: `BoundaryDrafted`, `BoundaryChangesRequested` and `BoundaryVersionApproved` are not handled in `Boundaries/Projectors/BoundaryDirectoryProjector.cs:7-12`, `Boundaries/Readers/CassieBoundaryDirectory.cs:61-63` or `Applications/Projectors/ApplicationBoundaryReferenceProjector.cs:12-17`.
- Rule: projector-design and query-design: no silent absence.
- Sequence: once `DraftBoundary` or `ReviewBoundaryDraft` is routed, the boundary never appears. A later known event then fails its predecessor check and stalls the projector.
- Fix: handle all three before mapping the commands. Do this before M10's fix.

**M16. Canonical program events have no projector, and freshness reports caught-up.** Latent, NEW, high confidence.
- Where: `ProgramRenamed`, `ProgramTargetsRevised`, `ProgramStageChanged` are missing from `Programs/Projectors/ProgramDirectoryProjector.cs` and `CassieProgramDirectory.cs:57-153`; `Programs/Services/ProgramDirectoryReadConsistency.cs:59-61` ignores them.
- Consequence: old names, targets and stages are served as current once those commands are routed.
- Fix: project them and count them as pending.

**M17. Boundary reads replay whole streams.** NEW, high confidence.
- Where: `Boundaries/Readers/BoundaryReader.cs:72-93`, called for each row by `CassieBoundaryDirectory.ListProgramAsync` (`:127-142`) and by GetAsync, versions and decisions.
- Rule: query-design: serve queries from read models, with bounded work.
- Consequence: one page costs each boundary's full history plus several content reads per fact. Program setup and impact reads build on it.
- Fix: store the view in the directory row.

**M18. Other queries hydrate aggregates, per row in lists.** NEW, high confidence for the files below.
- Where: `Applications/Handlers/GetApplicationImportProgressHandler.cs:39-73` (every target application); `Applications/Services/RestrictedApplicationVisibility.cs:66,91-94` (per row in lists); `Applications/Handlers/ListDirectedApplicationRelationshipsHandler.cs:72`; `Applications/Handlers/GetAccessReviewScopeHandler.cs:37-54`; `Applications/Services/VisibleApplicationPage.cs:33-47` and `Programs/Handlers/ListProgramsHandler.cs:66-86` (loop through the tenant directory until a page fills); `TechnologyInventory/Handlers/GetDataFlowHandler.cs:44,56`, `ListDataFlowRevisionsHandler.cs:50`, `ListInformationAssetBoundaryReferencesHandler.cs:41,55`.
- Rule: query-design: no hydration, bounded scans. The analyzer's PORTIA212 rows list more; those I read were mostly real, though some hydrate only to check a requested minimum revision.
- Fix: project visibility and import progress; cap rows examined and return a cursor.

**M19. Lagging projections are reported as 404.** NEW, high confidence.
- Where: `Programs/Handlers/GetProgramHandler.cs:46-48`, `Applications/Handlers/GetApplicationHandler.cs:56-58`, `Boundaries/Handlers/GetBoundaryHandler.cs:48-50`, `GetBoundaryVersionHandler.cs:36`, `GetEffectiveBoundaryVersionHandler.cs:39`, `ListBoundaryVersionsHandler.cs:62`, `ListBoundaryDecisionsHandler.cs:52`, `Programs/Handlers/ListProgramRevisionsHandler.cs:56`, `ListProgramBoundariesHandler.cs:46`.
- Rule: query-design: NotFound needs confirmed absence; otherwise return a retryable Unavailable.
- Sequence: create, then read with no minimum revision before the projector runs; the caller gets NotFound.
- Fix: on a missing row, check the source or checkpoint before answering.

**M20. Accepted named-record changes return a status URL that nothing serves.** NEW, high confidence on the missing route.
- Where: `NamedRecords/Models/NamedRecordAdmission.cs:148-150` returns `/api/v1/tenants/{tenant}/operations/{id}`. A search of `src/Badger.Host*` found no such route, only criteria-specific ones.
- Rule: validation-authority: pending, refused and unknown outcomes must be visible.
- Sequence: a create gets 202, then the name is taken and the change is cancelled. The caller cannot learn that.
- The same template exists in imports (`Applications/Services/ApplicationImportContent.cs:52`) and in at least seven features outside my scope.
- Fix: map an authorized operation-status query.

#### UNCERTAIN

- **U1. NameClaim** (`NamedRecords/Aggregates/NameClaim.cs:57-140`): each revision re-pins the claim even when the name is unchanged, and successive holders can claim and release one name without limit. Would be Major if names churn. Settled by a stated limit per name, or by skipping the re-pin when the name is unchanged.
- **U2. ComplianceProgram** (`Programs/Aggregates/ComplianceProgram.cs:175-225`): it has no terminal state by design. Settled by an expected-edit bound; M8 and m1 remove the growth that has no business meaning.

#### Minor

1. **No-op commands append facts without limit.** Program select, rename and targets append with ChangeCount 0 (`ComplianceProgram.cs:183-218`; rename and targets are latent). TechnologyComponent, InformationAsset and DataFlow also append unchanged revisions. aggregate-design. NEW.
2. **Appends after retirement.** `DeclaredApplication.Successors.cs:97-131` has no `_retired` check (the handler's check is advisory), and `ImportEffects.cs:152-162` fences retired or never-created applications. aggregate-design. NEW.
3. **A refused creation uses up its ID.** `NamedRecord.cs:103-107` says "already exists" although no record was created. NEW.
4. **Access-scope decisions accept an equal effective date.** `Applications/Rules/SystemInstanceAccessReviewScopeRules.cs` uses `<`; application-inventory.md requires strictly increasing. KNOWN rule.
5. **Boundary decisions rely on advisory checks with no repair.** `Boundaries/Services/BoundaryOperations.Responsibilities.cs:60-100` (membership); references in review and approve. validation-authority. The client-service citation is KNOWN (program-boundaries.md).
6. **Success without a fact leaves no retry evidence.** `NativeOperations/Services/UnitResponses.cs`, `Applications/Handlers/ReviseSystemInstanceHandler.cs:67-69`: the same ID can later be used for a different intent. command-design. NEW.
7. **Events repeat envelope data and carry snapshots.** Native facts hold tenant, resource ID, revision, sequence, actor and time beside the envelope, plus owner streams in `OperationProvenance`. `BoundaryApproved` carries the full header; `InformationAssetClassified` the full content. event-design. Seen in the 5 event files I sampled; systemic by construction. NEW.
8. **Response content is written before the retry lookup.** `TechnologyInventory/Models/InventoryOperations.cs`, `FreezeAsync`, used by data-flow, asset and component handlers; `UnitOperations` line 68. Leaves orphan content. NEW.
9. **Process record is a per-child ledger.** `Processes/Processes/ProcessRecord.cs`, `FitzKvProcessRecordStore.cs`: up to 16 MiB, rewritten at each step. NEW.
10. **Missing receiver counts as done.** `Processes/Processes/IndependentChildMaterializationProcess.cs:92-98`. All current receivers are registered, so this is a fail-open design, not a live fault. NEW.
11. **Cancellation loops over every target in one delivery.** `Applications/Reactors/ImportCancellationReactor.cs:126-184`. Command IDs are stable, so retries are safe, but one permanent failure blocks the reactor. reactor-design. NEW.
12. **Projector hydrates aggregates.** `Applications/Projectors/ApplicationDirectoryProjector.cs:108-140` hydrates the batch and a target per proof. projector-design. NEW.
13. **Growing or unbounded reads.** `FitzAccessReviewScopeDirectory.cs:73-75` rewrites the full decision list; `ProgramDirectoryReadConsistency.cs:57-62` scans without a cap; `Applications/Models/LegacySystemInstanceSource.cs:80` replays a whole stream; `TechnologyInventory/Models/TechnologyInventoryReferences.cs:117-126` hydrates every asset. NEW.
14. **Stale reads returned as non-retryable Conflict.** `GetBoundaryHandler.cs:43`, `GetProgramHandler.cs:41`, `GetApplicationHandler.cs:51`, `GetProgramSetupWorkHandler.cs:97,122` and the three history read-consistency helpers. NEW.
15. **No freshness signal** on ListApplications and ListPrograms. NEW.
16. **Successor approval and merge retirement can never succeed.** `PreviewApplicationChangeHandler.cs:979,986` always adds `open_work` and `engagements` to the pending contexts, and both callers require none. It fails closed, so nothing is corrupted. Traced in code, not run. Feature KNOWN for removal (AI-05).
17. **ApplicationRelationship is unused.** Only tests construct it, while the live data sits on DeclaredApplication (M2). NEW.
18. **SystemBoundary hides its refusal reason.** `SystemBoundary.cs:154-157` turns any `InvalidOperationException` into a generic Validation error, including programming faults. NEW.

#### Leads checked and dropped
- PORTIA220 on most `*ReadConsistency` classes: they read one event past the checkpoint. ApplicationDirectoryBacklog and SystemInstanceReadConsistency are capped at 256.
- Lost stream races quarantining a process: Portia marks them transient.
- Frozen import source revision: checked by the claim receiver.
- Retired instance in scope decisions: refused in the rules.
- Projector writes go through the batch transaction with the checkpoint.

### (c) Not read, or read in part

- Applications: GetApplicationImportRejectedReport, GetApplicationImportOmissionProposal, PreviewMissingApplicationImportRows, PreviewApplicationImportOmissionProposal, GetSystemInstance, GetApplicationRevision, ListApplicationRelationships, ListApplicationBoundaryReferences, ListSystemInstanceBoundaryReferences (at most the analyzer-flagged lines); much of PreviewApplicationChangeHandler; ApplicationImportReceivers about lines 897-1076; ApplicationImportPlanner, PlanWriter, GroupFold, Omissions, SourceView.
- Most Fitz directory readers and reference projectors, including the ControlVersion and Policy reference projectors.
- ProgramManagementAuthorizer and the other authorizers, so request-authorization was not audited in depth; ProgramRolloverApproverAuthority.
- ProductClientServiceHistory and its reader, CassieClientServiceDirectory.
- Some TechnologyInventory handlers: record, revise and list handlers for components, assets, locations and processes; PreviewInformationAssetChange.
- Most event record files (5 sampled). Tests were only searched.


---

## Portia audit: Criteria, MethodologyTemplates, ControlMappings, Policies, Commitments

Read-only source audit. No build, test or git write was run. Paths are relative to
`src/Badger.Core/Features/` unless they start with `src/`, `docs/` or `test/`.
No Blocker was substantiated. 21 Major, 16 Minor. "Latent" = the code path has no production registration or route today.

### (a) Aggregates (22)

| Aggregate (file) | Invariant | Stream (realm, area, id) | Bound | Verdict |
| --- | --- | --- | --- | --- |
| Policies/Aggregates/Policy.cs | One line of approved versions, at most one open proposal | tenant, policies, v5(tenant, program, identifier) | Event size capped (48 KB); event count none | VIOLATION M1 |
| Commitments/Aggregates/CommitmentDraft.cs | One governed draft/version line; Retired terminal | tenant, commitment-drafts, v5(tenant, program, kind:identifier) | None on count; assignment/constraint lists uncapped | VIOLATION M2 |
| Commitments/Governance/Aggregates/Commitment.cs (latent) | Same commitment line as CommitmentDraft | tenant, commitments, same id derivation | None; retains all accepted commands and versions | VIOLATION M3 |
| Commitments/Governance/Aggregates/CommitmentControlLink.cs (latent) | One commitment/control link state | tenant, commitment-control-links, v5(tenant, commitment, control) | None (relink) | VIOLATION M4 |
| ControlMappings/Aggregates/ControlCriterionMapping.cs | One mapping decision per control/edition/criterion | tenant, control-criterion-mappings, tuple identity | None; no terminal state | VIOLATION M5 |
| ControlMappings/Aggregates/CriterionApplicability.cs | One applicability decision per program/edition/criterion | tenant, criterion-applicability, tuple identity | None; no terminal state | VIOLATION M5 |
| MethodologyTemplates/Aggregates/MethodologyTemplate.cs | One open draft; ordered publications; Retired terminal | bdgrz, methodology-templates, template | None; start/publish/close dictionaries | VIOLATION M6 |
| MethodologyTemplates/Aggregates/MethodologyTemplateDraft.cs | One reviewed draft to approval/discard | bdgrz, v5(template, draft) | Terminal, but unlimited revise/return first | VIOLATION M7 |
| MethodologyTemplates/Aggregates/MethodologyTemplateContribution.cs | One contribution, reviewed once | tenant, contribution | About 3 events | OK |
| MethodologyTemplates/Aggregates/MethodologyTemplateNameClaim.cs (base NamedRecords/Aggregates/NameClaim.cs) | One holder per normalized name | name identity | Claim/release generations uncapped | UNCERTAIN: needs a release-frequency limit |
| MethodologyTemplates/Aggregates/TemplateApplication.cs | A later version starts only after the previous completes | tenant/program/template | Two events per version, no lifetime cap | VIOLATION M6 |
| MethodologyTemplates/Aggregates/TemplateVersionApplication.cs | Every listed entry has one outcome, then completion | tenant/program/template/version | At most 100 entries, about 202 events; terminal | UNCERTAIN: bounded, but a child ledger that CV-13 rejects |
| Criteria/Aggregates/CriteriaEdition.cs | One framework, label and publication lifecycle | bdgrz, criteria-{edition}, edition-{edition} | Terminal, but rename/abort cycles uncapped | VIOLATION M9 |
| Criteria/Aggregates/CriteriaEntry.cs | One current incarnation, one pending change, one witness | bdgrz, criteria-{edition}, v5(edition, identifier) | Payload capped; count none; no terminal | VIOLATION M8 |
| Criteria/Aggregates/CriteriaEditionValue.cs | One pending proposal per edition field | bdgrz, criteria-{edition}, edition-value-... | Uncapped while draft | UNCERTAIN: needs a revision limit per draft |
| Criteria/Aggregates/EditionLabelClaim.cs | One holder per label | bdgrz, criteria-edition-labels, v5(label) | None; losing requests append | VIOLATION M9 |
| Criteria/Aggregates/CriteriaEntryOperation.cs | One operation identity claim | operation id | 1 event | OK as an aggregate (see M10) |
| Criteria/Aggregates/CriteriaEditionValueOperation.cs | One operation identity claim | operation id | 1 event | OK as an aggregate (see M10) |
| Criteria/Aggregates/CriteriaSeedMetadata.cs | One seed metadata receipt | seed identity | 1 event | OK |
| Criteria/Aggregates/CriteriaSeedDisclosure.cs | One seed disclosure receipt | seed identity | 1 event | OK |
| Criteria/Aggregates/CriteriaSeedImport.cs | One seed import receipt | seed identity | 1 event | OK |
| Criteria/Aggregates/CriteriaTextOverlay.cs | One tenant overlay text line | tenant, criteria-text-overlays, v5(tenant, edition, identifier) | Revisions uncapped; no removal/terminal | UNCERTAIN: low churn; needs an accepted edit limit |

### (b) Findings: Major

#### M1 Policy has no lifetime event bound (KNOWN: docs/proposed/contexts/policies.md, Open question 4)
- Where: Policies/Aggregates/Policy.cs:262-276, 297; Policies/Rules/PolicyRules.cs:342 (revise), 420 and 575 (review), 493-514 (periodic confirmation).
- Rule: aggregate-design, bounded history and a limit on repeatable cycles; independent lifecycles get their own stream.
- Sequence: repeat review on one revision (also after an accept), propose/request-changes on retirement, or ConfirmPeriodicReview with a fresh DecisionId. The last has no due-date check.
- Consequence: every hydration replays the whole history. Draft review and periodic review share one stream.
- Fix: a stream per proposal/draft and per review period; the line records only approved versions. Refuse a second review of a decided revision and a confirmation before the due window.
- Confidence: high.

#### M2 CommitmentDraft allows unlimited review of one revision and unlimited responsibility churn (NEW)
- Where: Commitments/Rules/CommitmentRules.cs:344-396; Commitments/Aggregates/CommitmentDraft.cs:278-281.
- Rule: aggregate-design, bounded history, lifecycle, independent lifecycles.
- Sequence: send `request_changes` with new decision ids. Only the `accept` branch checks `LatestEffectiveRevision` (line 374), so this also works on an already effective revision. Assign/revoke responsibility has no cap either.
- Consequence: unbounded stream. CommitmentAuthorityContent rewrites the whole Assignments and DecisionConstraints lists per event, so stored bytes grow quadratically.
- Fix: one decision per revision, a revision cap, a separate responsibility owner, deltas instead of full lists.
- Confidence: high.

#### M3 Governance Commitment duplicates the CommitmentDraft invariant and is unbounded (KNOWN: docs/proposed/contexts/commitments.md, "Superseded owners"; latent)
- Where: Commitments/Governance/Aggregates/Commitment.cs.
- Rule: aggregate-design, one owner per invariant; bounded replayed state.
- Sequence: propose/revise/review/discard/approve repeats; replay retains `_accepted` (every command) and `_versions` (full terms). After a never-approved draft is discarded neither Propose nor Draft is possible, so the identity is stuck.
- Consequence: if wired, two owners decide the same commitment with the same derived id.
- Evidence of latency: CommitmentGovernanceHandler and CommitmentControlLinkHandler have no registration.
- Fix: choose one owner before wiring, remove the other, retain only current draft plus latest version.
- Confidence: high.

#### M4 CommitmentControlLink relink cycle is unbounded (KNOWN: relink is intended in docs/proposed/contexts/commitments.md; latent)
- Where: Commitments/Governance/Aggregates/CommitmentControlLink.cs.
- Rule: aggregate-design, repeatable cycles need a limit.
- Sequence: link/unlink/relink; `_accepted` grows each time. Fix: a stream per link period, or a cap. Confidence: high.

#### M5 Mapping and applicability lines never end (KNOWN design, no bound stated: docs/proposed/contexts/control-environment.md:128-134, criteria.md)
- Where: ControlMappings/Aggregates/ControlCriterionMapping.cs, CriterionApplicability.cs; ControlMappings/Rules/ControlCriterionMappingRules.cs (`_versions`); ControlCriterionMappingReducer.cs:33-66.
- Rule: aggregate-design, bounded history; projector/event design, no unbounded lists.
- Sequence: propose, accept or reject, retire or withdraw, propose again.
- Consequence: each command and read composes the whole line with content reads. The projected view stores all Versions in one KV row, which grows until it reaches the store's value limit.
- Fix: a proposal owner per proposal with a small current-decision line; one row per version.
- Confidence: high.

#### M6 MethodologyTemplate and TemplateApplication grow with every version (KNOWN: docs/proposed/contexts/firm-methodology.md:200-216, 269-271, 379-381, 555-557)
- Where: MethodologyTemplates/Aggregates/MethodologyTemplate.cs:66-68; TemplateApplication.cs (`_versionApplications`, `_versionCompletions`).
- Rule: aggregate-design, bounded event count and replayed state. Both classes also carry a legacy and a V4 lifecycle.
- Sequence: start/close drafts repeatedly; apply each new version. Dictionaries keep every operation.
- Fix: retain the latest decision only, cap abandoned drafts, split legacy and V4 owners. Confidence: high.

#### M7 MethodologyTemplateDraft loses retry evidence (NEW), and revise/return is uncapped (KNOWN: firm-methodology.md:555)
- Where: MethodologyTemplates/Aggregates/MethodologyTemplateDraft.cs:76-81, 93-102; Handlers/ReviseMethodologyTemplateDraftV3Handler.cs:30, ReviewMethodologyTemplateDraftHandler.cs:19, ApproveMethodologyTemplateDraftHandler.cs:19 (CommandId not passed to the owner).
- Rule: command-design, a retry is recognised by operation id, intent and actor before current-state refusals.
- Sequence: Revise commits and the reply is lost; another revision or approval follows; the retry gets Conflict. Same for Review after a new revision or a terminal state.
- Consequence: an accepted command is reported as refused. A second command id with equal content is also silently confirmed.
- Reach: routes exist (src/Badger.Host.Api/Program.cs:215-232), but V3 template creation is not registered, so new drafts cannot start from a new template today.
- Fix: put the command id and intent digest in the facts; check them first. Cap revisions. Confidence: high.

#### M8 CriteriaEntry is unbounded, and refusals and no-ops append (KNOWN: docs/proposed/reviews/criteria-bounded-owner-redesign.md:71; no-op receipts: criteria-label-intake-and-summary-noop.md)
- Where: Criteria/Aggregates/CriteriaEntry.cs:312 (witness refusal), 406-412 (summary unchanged), 422-441 (summary refused).
- Rule: aggregate-design, refusals and retries do not append; bounded history.
- Sequence: summary corrections with stale or unchanged text under new operation ids, or repeated publication attempts. Fencing an absent entry also creates its stream.
- Consequence: caller mistakes grow authoritative history.
- Fix: put operation outcomes in the per-operation stream that already exists; cap incarnations and attempts. Confidence: high.

#### M9 CriteriaEdition cycles and EditionLabelClaim refusals are unbounded (KNOWN: criteria-implementation-status.md:136-138; criteria-edition-selected-operation-review.md:15; criteria-label-refusal-review.md)
- Where: Criteria/Aggregates/CriteriaEdition.cs:48-52; EditionLabelClaim.cs:34-37, 204-224.
- Rule: aggregate-design, cycles need a limit; refusals do not append.
- Sequence: rename request/cancel or publish/abort repeated before publication; every losing claimant adds a refusal to the label holder's stream.
- Consequence: an unrelated edition's failed request grows the holder's stream.
- Fix: cap attempts; record the refusal on the requesting edition or request owner. Confidence: high.

#### M10 One criteria command saves two aggregates (KNOWN in part: docs/proposed/reviews/criteria-entry-operation-claim-review.md)
- Where: Criteria/Services/CriteriaEntryOperations.cs:198 then 210; CriteriaEditionValueOperations.cs:126 then 152.
- Rule: command-design, one aggregate save per execution; cross-owner work goes through a reactor.
- Sequence: the operation claim commits; the process stops or the target save is refused.
- Consequence: a durable claim with no outcome. No reactor handles the claim events and no fence caller exists, so only the client's own retry can resume it.
- Fix: command saves the claim only; a reactor applies it to the target and records a terminal result. Confidence: high.

#### M11 Permanent criteria refusals are returned as "pending" indefinitely (consequence NEW)
- Where: Criteria/Services/CriteriaEntryOperations.cs:190-193, 227-230; CriteriaEditionValueOperations.cs:119-120, 160-161 (`_ = result; return Pending`).
- Rule: code-review rubric, missing refusal resolution; validation-authority, pending must reach an outcome.
- Sequence: propose a structural change or edition value with a stale revision. The call succeeds with a pending receipt, and repeats do the same. Only stale summaries settle (line 180).
- Consequence: the client cannot tell refused from in progress.
- Counter-evidence checked: the comment at 190-193 justifies pending for a possible same-id race, but nothing later resolves it.
- Fix: record a refusal in the operation stream and return it. Confidence: high.

#### M12 Commitment approval scans all boundaries and controls, and is impossible above 2,000 (NEW)
- Where: Commitments/Services/CommitmentImpactService.cs:58-59, 113-178 (hydration per control at 164); Commitments/Handlers/ApproveCommitmentDraftHandler.cs:38-43.
- Rule: docs/proposed/contexts/conventions.md CV-13, write decisions must not scan children; query-design, bounded reads.
- Sequence: a program has more than 2,000 boundaries or controls. `Complete` is false and approval always returns Conflict.
- Consequence: permanent refusal, and up to 2,000 stream replays per preview and per approval.
- Fix: a dependent index keyed by commitment; acknowledge a bounded digest/watermark. Confidence: high.

#### M13 Mapping commands scan the whole tenant area to find a proposal (NEW)
- Where: ControlMappings/Readers/ControlMappingReader.cs:106-127, ApplicabilityReader.cs:106. Callers: ReviewControlCriterionMappingHandler.cs:69, RetireControlCriterionMappingHandler.cs:60, WithdrawCriterionNotApplicableHandler.cs:60, ReviewCriterionApplicabilityHandler.cs:67, and both get handlers (:33).
- Rule: query-design, unbounded scans; command-design, commands address their owner.
- Sequence: any review/retire/withdraw, including an exact retry, reads from EventCursor.Start before the retry lookup.
- Consequence: cost grows with all tenant mapping history.
- Counter-evidence: it is source-backed, so a 404 is not a projection lie.
- Fix: carry the tuple in the command, or key the stream by proposal id. Confidence: high.

#### M14 Coverage and mapping lists replay sources per page (KNOWN in part: criteria.md calls the edition authority unqualified; docs read-model-migration.md:47-48 lists the directories as remaining)
- Where: ControlMappings/Handlers/ListCriteriaCoverageHandler.cs:95, 112, 141, 228; ControlMappings/Services/RuntimeCriteriaCoverageSource.cs:28-66; Criteria/Services/FitzCriteriaSourceCutCoverage.cs:23-58; ControlMappings/Services/CriteriaCoverageReadConsistency.cs:37-133; ListControlCriterionMappingsHandler.cs:34-44; ListCriterionApplicabilityHandler.cs:35-44.
- Rule: query-design, keep hydration in the write path; no unbounded scans.
- Sequence: one coverage page replays the edition area; each proposal calls an authority that rescans that area from offset 0. It also hydrates the program and each control. Lists load every program row, then paginate in memory.
- Consequence: at least quadratic source reads per page.
- Fix: a coverage projection with a checkpoint and keyset pages. Confidence: high.

#### M15 Policy queries replay whole histories (NEW)
- Where: Policies/Readers/PolicyReader.cs:49-98; GetPolicyHandler:21, GetPolicyVersionHandler:22, GetEffectivePolicyVersionHandler:25, ListPolicyVersions:16, ListPolicyDecisions:16, PreviewPolicyImpact:14; FitzPolicyDirectory.cs:125-151.
- Rule: query-design, keep aggregate hydration in the owning write path.
- Sequence: each read hydrates, then replays again with three content reads per event. The policy list does this per row, up to 200. One mismatched row fails the page.
- Fix: serve versions, decisions and summaries from projected rows with a freshness check. Confidence: high.

#### M16 Commitment queries replay whole histories (NEW)
- Where: Commitments/Readers/CommitmentReader.cs:48-99; FitzCommitmentDraftDirectory.cs:127-143, 174-200; Commitments/History/FitzCommitmentDraftHistoryDirectoryV1.cs:115-126.
- Rule: query-design, as M15.
- Sequence: draft list replays one stream per row; revision/decision pages replay the same stream once per returned row (up to 200 times).
- Fix: as M15; at least read the stream once per page. Confidence: high.

#### M17 Commitment decision list can be silently stale (NEW)
- Where: Commitments/Services/CommitmentVersionReadConsistency.cs:71-84; Commitments/Handlers/ListCommitmentDecisionsHandler.cs:39-59.
- Rule: code-review rubric, silent read-model absence or freshness lie; query-design, confirmed versus unconfirmed absence.
- Sequence: a first review commits and the projector is behind. EffectiveVersionCount is 0, so EnsureVersionsAsync returns Success and the list is an empty 200. After a version exists, a later request_changes is missed the same way.
- Fix: compare the decision projection with the source revision and return the existing transient "has not reached the source" error. Confidence: high.

#### M18 Template entry application saves up to three times across two owners (NEW; latent)
- Where: MethodologyTemplates/Handlers/ApplyMethodologyTemplateEntryHandler.cs:81, 112 (188-210), 128 (212-214).
- Rule: command-design, one save per execution and no nested dispatch (PORTIA221 is a true positive).
- Sequence: prepare the proposal base, dispatch the destination command, then record the outcome. Acceptance readback makes a crash recoverable, so this is a shape violation and not corruption.
- Latency: the handler, its reactor, V4 apply, V4 opening and completion are not registered in src/Badger.Host.
- Fix: three steps driven by reactors on committed facts. Confidence: high.

#### M19 A permanent destination refusal is retried as transient and blocks later entries (NEW; latent)
- Where: ApplyMethodologyTemplateEntryHandler.cs:79, 120-122; Reactors/MethodologyTemplateEntryApplicationReactor.cs:23-31.
- Rule: reactor-design, do not swallow refusals; one effect per reaction; intervention path.
- Sequence: the applier loses membership, or a proposal's destination was never approved. The refusal becomes Pending; the reactor stops at that entry out of at most 100; the workload retries, then suspends at its attempt limit.
- Consequence: remaining entries and later tenant events stall. Contradicts docs/proposed/reviews/methodology-destination-entry-execution.md:31-32 ("Permanent destination refusals become terminal reasoned outcomes").
- Fix: record a refused outcome for non-transient errors; one durable work item per entry. Confidence: high.

#### M20 Cross-owner reads are used as final authority with no pending state
- Where: Commitments/Handlers/CreateCommitmentDraftHandler.cs:64-75 (client service and provider) and Commitments/Services/CommitmentOperations.Responsibilities.cs:60-100 (membership): NEW. ControlMappings/Handlers/ProposeControlCriterionMappingHandler.cs:104-121, ProposeCriterionNotApplicableHandler.cs:95-108 and the review handlers (selected edition, approved control version): KNOWN, docs/proposed/contexts/criteria.md CriterionApplicability.
- Rule: validation-authority, such reads are advisory; record pending and obtain the participant's committed outcome.
- Sequence: the other owner changes between the read and the append; the fact is committed as accepted.
- Fix: a pending fact settled by the participant, or a documented policy that permits the race.
- Confidence: high on the shape, medium on severity. What would settle it: a product decision on whether each race matters.

#### M21 Methodology queries replay template lines, per row in lists (NEW)
- Where: MethodologyTemplates/Handlers/ListMethodologyTemplatesHandler.cs and ListMethodologyTemplatesV2Handler.cs (loop over up to 200 identities); Readers/MethodologyTemplateLineReader.cs:68-124; MethodologyTemplateReader.cs:54-135, 156-201; TemplateApplicationReader.cs:47-94; Handlers/GetTemplateApplicationV4Handler.cs (hydrates; latent).
- Rule: query-design, as M15.
- Sequence: each list row replays its template stream and loads the published entry body only to return name and status.
- Fix: put name, status and updated time on the catalog row. Confidence: high.

### (b) Findings: Minor

1. Events repeat envelope metadata and mutable snapshots (event-design: "Do not repeat AggregateId, StreamId, EventId, AggregateVersion, OccurredOn in the payload"). src/Badger.Common/Features/Policies/Events (PolicyAuthorityHeader), Commitments (CommitmentAuthorityHeader), ControlMappings (MappingLineHeader), Governance events (full ApprovedCommitment), Criteria events (ActorAttribution plus AccessAdmissionEvidence), and OperationProvenance in all native facts. KNOWN by design for criteria admission evidence (criteria.md); NEW elsewhere. Systemic. High.
2. Template events repeat derivable EntryKeys / EntriesToCreate / EntriesToPropose, capped at 100. event-design, derived values. NEW. High.
3. CommitmentDraft.cs:252-261 appends when ChangeCount is 0. aggregate-design. Near unreachable. NEW. Low.
4. CriteriaEdition.cs:179-203 FenceOperationAttempt has no terminal-state check, and it and the other fence methods have no production caller. aggregate-design, reactor-design intervention. Latent. NEW. High.
5. Retry lookup follows current-state checks: ApplyMethodologyTemplateV4Handler.cs:23-28 before 33 (latent); SetCriteriaTextOverlayHandler.cs:58-68; CommitmentGovernanceHandler.cs:66-68 (latent). command-design. NEW. Medium.
6. CreateMethodologyTemplateLineHandler.cs:37 dispatches a refusal command from a handler (latent). ReconcileCriteriaLabelSignalHandler.cs:129, 135 and ReconcileCriteriaPublicationSignalHandler.cs:62, 66 dispatch two commands in sequence; at most one commits. command-design. NEW. High.
7. The criteria reconcilers replay the edition/label stream several times per signal (:156, 182, 211, 228, 266, 285). NEW. High.
8. Observability lag returned as a non-transient Conflict: ApplyCriteriaLabelConfirmationHandler.cs:24, 32; ConfirmCriteriaEditionLabelHandler.cs:29, 49, 58; CompleteCriteriaPublicationAbortHandler.cs:26, 33; PinCriteriaPublicationWitnessHandler.cs:28; FenceCriteriaPublicationWitnessHandler.cs:27; ReserveCriteriaEditionLabelHandler.cs:28. Both reconcilers convert Conflict to transient, which hides the error but also retries real conflicts every 15 s. NEW. High.
9. Transient failures never escalate: CriteriaWorkerRegistrationExtensions.cs:62-69 sets FailureAttemptLimit to int.MaxValue, and Processes/Processes/ProcessDriver.cs:142-149 has no transient attempt cap. Permanent failures do suspend or quarantine. reactor-design, intervention path. NEW. Medium.
10. CriteriaEditionLabelRequestReactor, CriteriaEditionLabelConfirmationReactor and CriteriaPublicationWitnessReactor are unregistered duplicates of the signal path. NEW. High.
11. PlatformCriteriaSeedWorker.cs:36 catches Exception broadly and retries every 5 s; a Conflict only logs. reactor-design, catch-alls. NEW. Medium.
12. Tenant-wide or area-wide freshness gates return transient conflicts while any unrelated event is pending: policy directory, mapping lists (CriteriaCoverageReadConsistency.cs:135-145), overlays, methodology directory. ListCriteriaCoverageHandler.cs:119 returns "pending" forever for an edition the program never selected. query-design. NEW. High.
13. Waiver revocation is read before the append and not rechecked: Policies review/approve and ReviewCriterionApplicabilityHandler.cs:106-108. validation-authority. NEW. Medium.
14. ApprovePolicyHandler.cs:37-45 needs the campaign projection to be caught up before it can approve. validation-authority. NEW. Medium.
15. Retiring a mapping takes effect with no review (RetireControlCriterionMappingHandler.cs:43-97), while docs/proposed/contexts/control-environment.md:131-141 (CE-04) models unmapping as a reviewed proposal. Document/code mismatch. NEW. High.
16. Template workflow is partly wired in src/Badger.Host/BadgerServiceCollectionExtensions.cs:1858-1888, 1953-1956: draft start/review/approve are registered, but V3 creation, V4 apply, entry application, V4 opening and completion are not. An opened version application therefore has no registered driver to complete it. NEW. High on registration, medium on intent (I found no doc stating it).

### Checked and not reported
- Native operation retry (NativeOperations/Models/NativeOperationExecutor.cs) decides by id, intent and actor before preparing, saves once, and rechecks inside the save.
- Policy, commitment, mapping and runtime criteria projections write rows and checkpoint atomically.
- Runtime criteria catalog returns NotFound only with complete coverage.
- Criteria signal intake persists a durable process record before the checkpoint moves.
- No credentials found in event payloads read.

### (c) Not read, or only sampled
- Not read: Criteria CriteriaEntryDecisionAuthority, CriteriaEditionValueDecisionAuthority, the *EvidenceVerifier types, CriteriaValueEditionParticipantVerifier, HumanBinding/SeedBinding verifiers, CriteriaLabelReleaseRules, CriteriaLabelRefusalCommitter/Verifier, CriteriaLabelSourceVerifier.
- Not read: Criteria handlers ReleaseCriteriaEditionLabel, FenceCriteriaEditionLabelRequest, ApplyCriteriaLabelReservation, DecideCriteriaEditionLabelRefusal; static catalog list handlers and CriteriaCatalog services.
- Not read: PlatformCriteriaSeedWriter.Entry/.Coverage, FitzRuntimeCriteriaCatalog.Values/.LegacyEdition.
- Skimmed: MethodologyTemplates Rules and some small handlers and authorizers.
- Sampled only: legacy event upcasters, tests, host wiring.
- Not measured: real stream sizes or read cost. Nothing was executed.


---

## Portia audit: Examinations, Readiness, SystemDescription, AuditorRequests, AuditPackages, AuditPopulations

Read-only. No builds, tests or git writes were run; every finding is from reading code. Paths are relative to
`src/Badger.Core/Features/` unless they start with `docs/` or `test/`.
"Dormant" = no production registration or caller was found. Skill names are `portia-*`.

Totals: 21 aggregates (7 OK, 14 VIOLATION). 0 Blocker, 31 Major, 16 Minor.
No Blocker: I traced no cross-tenant read, authorization bypass or split-commit corruption in scope.

### (a) Aggregates

| Aggregate (file) | Invariant | Stream ID (realm = tenant) | What bounds it | Verdict |
|---|---|---|---|---|
| AuditOutcome (`Examinations/Aggregates/AuditOutcome.cs`) | An auditor outcome is immutable once recorded | `audit-outcomes/{outcomeId}` | One fact, 48 KiB cap | OK |
| Examination (`Examinations/Aggregates/Examination.cs`) | Setup, signers and close of one examination | `examinations/{examinationId}` (:21) | Nothing while open; `_accepted` map grows with each command | VIOLATION, dormant (M9, M10) |
| ExaminationEngagement (`Examinations/Aggregates/ExaminationEngagement.cs`) | Engagement terms, then frozen baseline lineage | `examinations/{examinationId}` (:53) | Nothing: revisions and amendments unlimited, no terminal state | VIOLATION (M1, M9, M11) |
| ExaminationSignOff (`Examinations/Aggregates/ExaminationSignOff.cs`) | One sign-off is immutable | `examination-signoffs/{signOffId}` (:66) | One fact, 48 KiB | VIOLATION: identity (M15) |
| ManagementRepresentationLetter (`Examinations/Aggregates/ManagementRepresentationLetter.cs`) | One letter and its named signatures | `management-representation-letters/{letterId}` (:67) | One record + at most 8 signatures, 48 KiB | OK on bound (snapshots: m1) |
| ManagementAssertion (`Examinations/Aggregates/ManagementAssertion.cs`) | One assertion's wording, decision, signature | `management-assertions/{assertionId}` (:69) | 32 versions; cumulative snapshot in every event | VIOLATION (M13) |
| TypeIIPlan (`Examinations/Aggregates/TypeIIPlan.cs`) | One reviewed and approved plan | `type-ii-plans/{planId}` (:75) | 24 versions; cumulative snapshot in every event | VIOLATION (M12) |
| AuditObservation (`Examinations/Aggregates/AuditObservation.cs`) | Attributed observation and corrections | `audit-observations/{observationId}` (:76) | Event size only; corrections, responses, links unlimited | VIOLATION, dormant (M14) |
| ProgramReadiness (`Readiness/Aggregates/ProgramReadiness.cs`) | One run or decision at a time per program | `{Area}/IdentityOf(tenant, program)` (:119) | Nothing: endless run/adopt/decide cycle | VIOLATION (M3, M16) |
| ReadinessGapPlan (`Readiness/Aggregates/ReadinessGapPlan.cs`) | Current plan for a gap, and its decision use | `{Area}/IdentityOf(tenant, program, gap)` (:76) | Nothing: plans, annotations, uses | VIOLATION (M17) |
| ReadinessAssessment (`Readiness/Aggregates/ReadinessAssessment.cs`) | One immutable computed result | `{Area}/IdentityOf(tenant, program, assessment)` (:70) | One fact, content refs | OK |
| ReadinessAssessmentRecord (`Readiness/Aggregates/ReadinessAssessmentRecord.cs`) | One immutable recorded result | `{Area}/{assessmentId}` (:20) | One fact, content ref | OK |
| TypeIEntryDecision (`Readiness/Aggregates/TypeIEntryDecision.cs`) | One immutable entry decision | `{Area}/{decisionId}` (:18) | One fact, but an uncapped inline gap list | VIOLATION: event size (M18) |
| SystemDescription (`SystemDescription/Aggregates/SystemDescription.cs`) | Reviewed and approved description line | `{Area}/{descriptionId}` (:47) | Nothing: draft/approve/successor cycle; no-op commands append | VIOLATION (M19) |
| AuditorRequest (`AuditorRequests/Aggregates/AuditorRequest.cs`) | Terms, admitted children and resolution | `{Area}/{requestId}` (:97) | Nothing: children, edits, resolve/reopen cycle | VIOLATION (M2, M4, M20) |
| AuditorResponse (`AuditorRequests/Aggregates/AuditorResponse.cs`) | Exact version reviewed, delivered, dispositioned | `{Area}/{derived id}` (:100) | Nothing before delivery; use facts after it | VIOLATION (M21) |
| AuditorFeedbackThread (`AuditorRequests/Aggregates/AuditorFeedbackThread.cs`) | One comment | `{Area}/{derived id}` (:67) | One fact | OK |
| AuditorSampleSelection (`AuditorRequests/Aggregates/AuditorSampleSelection.cs`) | One selection | `{Area}/{derived id}` (:69) | One fact | OK |
| AuditPackageManifest (`AuditPackages/Aggregates/AuditPackageManifest.cs`) | Exact versioned package and disclosure | `{Area}/{packageId}` (:79) | Nothing: versions, builds, validations, disclosures, deliveries | VIOLATION (M22) |
| AuditPackageDelivery (`AuditPackages/Aggregates/AuditPackageDelivery.cs`) | One delivery receipt | `{Area}/{derived id}` (:37) | One fact | OK |
| AuditPopulation (`AuditPopulations/Aggregates/AuditPopulation.cs`) | Classified, reconciled, frozen population | `audit-populations/{populationId}` (:42) | Only a 16 MiB content cap that becomes a dead end | VIOLATION (M23) |

### (b) Findings

#### Major: broken or stuck flows

**M1. Ninth baseline amendment stops the tenant's examination directory.** NEW, live, high confidence.
`Examinations/Rules/ExaminationEngagementRules.cs:287` increments `AmendmentDepth` with no cap;
`Examinations/Readers/FitzExaminationEngagementDirectory.cs:169-170` throws for depth > 8 or more than 256 changed records.
- Rule: aggregate-design (limits belong to the owner that decides); projector-design (a projector applies committed facts).
- Sequence: freeze a baseline, amend it nine times. The ninth fact commits; the projector throws on every redelivery.
- Consequence: `ExaminationEngagementDirectoryV4` stops for that tenant. Queries that wait for the area to catch up
  (`Examinations/Handlers/GetTypeIBaselineHandler.cs:143`) cannot complete for any of its examinations.
- Support: `test/Badger.Core.Tests/Features/Examinations/Tests/ExaminationEngagementNativeHistoryTests.cs:198-224` deliberately
  accepts depth 11 on the owner side. No test sends that history through the directory.
- Fix: remove both caps from the projector, or enforce one shared limit in the owner. Add a projector test at depth 9+.

**M2. One non-accepted response makes an auditor request permanently unresolvable.** NEW, live, high confidence.
`AuditorRequests/Projections/AuditorRequestHistorySnapshot.cs:78-80` requires naming every admitted response;
`AuditorRequests/Handlers/ResolveAuditorRequestHandler.cs:145-147` requires each to be "accepted".
`AuditorRequests/Aggregates/AuditorResponse.cs:211-213` blocks revising a delivered response and `:264-265` makes its disposition immutable.
- Rule: aggregate-design (every lifecycle state needs a legal way forward); code-review (missing compensation).
- Sequence: deliver a response, record `rejected` or `changes_requested`, deliver and accept a second response, resolve: refused.
  An abandoned draft has the same effect. No withdraw or discard command exists.
- Docs disagree with the code: `docs/proposed/contexts/auditor-collaboration.md:383-387` blocks closing only on drafts and
  answers `more_needed` with a new response.
- Fix: let a later response supersede an earlier one, add draft discard, and require acceptance only of current responses.

**M3. A permanently failed readiness run blocks the program's readiness for good.** NEW, live, high confidence on the code path.
`Readiness/Processes/ReadinessRunProcess.cs:43-49` has no abort receivers. `Readiness/Handlers/ComputeReadinessAssessmentHandler.cs:84-88`
returns Permanent, and `Processes/Processes/ProcessDriver.cs:172-179` then quarantines the process.
`Readiness/Aggregates/ProgramReadiness.cs:363` is the only place `_pendingAdoption` is cleared (on adoption).
- Rule: reactor-design (refusal and intervention path); validation-authority (pending must reach a committed outcome).
- Sequence: a run is accepted, a release changes `ReadinessRules.Version` before compute runs, compute returns Permanent.
  Content integrity failures take the same route.
- Consequence: every later run or decision gets "retry when it is adopted" (`ProgramReadiness.cs:214-215, 228-229`).
  Quarantined is terminal (`Processes/Processes/ProcessRecord.cs:87`), and I found no command that resumes it.
- Fix: add a run-failed fact and an abort receiver that clears the pending adoption.

**M4. A quarantined resolution leaves an auditor request sealed.** NEW, live, medium confidence.
`AuditorRequests/Aggregates/AuditorRequest.cs:433-454` clears `_pending` only on resolved or canceled, while `:185` refuses writes.
Permanent results such as `AuditorRequests/Handlers/AuthorizeAuditorResponseRequestResolutionUseHandler.cs:110`, or an integrity
failure in the driver, quarantine the process without canceling.
- Rule: reactor-design (intervention path). Consequence: no edit, response or cancel is possible on that request.
- Confidence is medium because the permanent branches need a damaged or mismatched source.
- Fix: cancel the resolution on permanent failure, or add an operator command to cancel or resume.

**M5. Refusal fences save many aggregates inside one command.** NEW, live, high confidence.
`Readiness/Processes/ReadinessDecisionFences.cs:73` and `:131`; `AuditorRequests/Processes/AuditorRequestResolutionFences.cs:80` and `:119-131`.
- Rule: command-design (at most one aggregate save per execution, including helpers; fan out as queued commands).
- Sequence: one authorize or complete receiver refuses; the same execution saves the parent abort, then loops over every gap plan or response.
  Callers: `Readiness/Processes/ReadinessDecisionCompleter.cs:98,143,152`, `Readiness/Handlers/AuthorizeReadinessGapPlanReadinessDecisionUseHandler.cs:155`,
  `AuditorRequests/Handlers/AuthorizeAuditorResponseRequestResolutionUseHandler.cs:178`.
- Consequence: execution time grows with child count; a mid-loop failure leaves a partial settle that relies on redelivery. IDs are stable, so retry converges.
- Fix: return `Rejected` and let the process's abort and settle stages queue each owner. The analyzer flags only the readiness file.

**M6. Population export saves several aggregates in one command.** NEW, live, high confidence.
`AuditPopulations/Handlers/GenerateAuditPopulationExportHandler.cs`: `evidenceIntake.CaptureAsync` (saves EvidenceArtifact, twice),
`EnsureRetentionAsync` -> `RecordBasisAsync` (ArtifactRetentionBasis), then `AppendUnqualifiedAsync` (AuditPopulation).
- Rule: command-design (one aggregate save). Not flagged by the analyzer.
- Consequence: a failure between saves leaves an artifact or retention record with no export. Derived IDs make most retries converge.
- Fix: accept the export as one fact, then run capture, retention and completion as separate receivers.

**M7. Retrying a Type II plan review always conflicts.** NEW, live, high confidence.
`Examinations/Aggregates/TypeIIPlan.cs:159-164` compares `prior.ReviewedAt == reviewedAt`, but
`Examinations/Handlers/ReviewTypeIIOperatingPlanHandler.cs:38` passes a fresh `clock.GetUtcNow()`.
- Rule: command-design (same identity, intent and actor confirms the original result).
- Sequence: the review commits, the reply is lost, the client retries: "immutable review decision" conflict.
- Fix: compare outcome, comments and reviewer ID only. The display name should not be compared either.

**M8. Retry lookup runs after current-state checks.** NEW, live, high confidence.
- `Examinations/Handlers/RecordExaminationOutcomeHandler.cs:114-134` and `RecordManagementAssertionHandler.cs:188-198`: no owner lookup before the package and artifact checks.
- `Examinations/Handlers/RecordManagementRepresentationLetterHandler.cs:76-151` before the lookup at `:161`.
- `Examinations/Handlers/SignManagementRepresentationLetterHandler.cs:50-55`: artifact must still be available.
- `Readiness/Handlers/DecideTypeIEntryV3Handler.cs:37` and `RecordReadinessAssessmentHandler.cs:55`: program must still be active before `Replay`.
- Rule: command-design (authorize, find the operation in the owner's facts, then preflight).
- Sequence: the command commits, the reply is lost, the artifact is quarantined or the program retires, the retry is refused.
- Fix: hydrate the owner and resolve the retry straight after authorization.

#### Major: aggregate boundaries

**M9. Two aggregate types share one stream address.** NEW, dormant collision, high confidence.
`Examinations/Aggregates/Examination.cs:21` and `ExaminationEngagement.cs:53` both use `examinations/{examinationId}` with different event handlers.
- Rule: aggregate-design (one identity owns one stream). Portia's `Aggregate.Apply` throws on an event with no handler.
- Consequence: once setup handlers are registered, whichever type writes second cannot hydrate. Both replacements are planned
  (`docs/proposed/contexts/examinations.md:627`), but the collision is not recorded.
- Fix: give `Examination` its own area before registering its handlers.

**M10. Examination is unbounded while open.** NEW, dormant. `Examinations/Aggregates/Examination.cs:54-127`; `_accepted` at `:16,166`.
Auditor, date and signer changes have no limit, and the accepted-command map is replayed in full. Rule: aggregate-design (bounded history and state).
Fix: cap changes, or move confirmations to their own owners.

**M11. ExaminationEngagement is unbounded and mixes two lifecycles.** KNOWN `docs/proposed/contexts/examinations.md:627`. Live.
`Examinations/Aggregates/ExaminationEngagement.cs:81-91`; `Examinations/Rules/ExaminationEngagementRules.cs:150` (revise), `:287` (amend).
Engagement terms and baseline versions share a stream, and the reader replays it twice and loads every version's content
(`Examinations/Readers/ExaminationEngagementReader.cs:51-59`). Fix: one TypeIBaseline owner per version.

**M12. TypeIIPlan events carry the whole cumulative state.** KNOWN in part (`docs/proposed/contexts/examinations.md:181-232`, EX-09). Live.
`Examinations/Aggregates/TypeIIPlan.cs:57-61, 238-254`. Rule: event-design (facts, not mutable snapshots).
- Sequence: a plan accepted just under 48 KiB cannot be reviewed, because the review event repeats the state and adds to it.
- `TypeIIPlan.Revise` has no production caller, so a `changes_requested` plan has no way forward under the same ID.
- Identity is `PlanId`, so one examination can have two plans (EX-09 wants one).
- Fix: record review and approval deltas, hold plan content by reference, key by examination.

**M13. ManagementAssertion has the same snapshot shape.** KNOWN in part (`docs/proposed/contexts/examinations.md:340-362`). Live.
`Examinations/Aggregates/ManagementAssertion.cs:53-55, 209-248`. The current version is stored twice in each event. `Revise` (`:101`) takes no operation ID,
so a retry would be refused as stale; it has no production caller today. Fix as M12, and add an operation ID to `Revise`.

**M14. AuditObservation is unbounded.** NEW, dormant. `Examinations/Aggregates/AuditObservation.cs:107-161`: corrections, responses and finding links
have no limit or terminal state. Rule: aggregate-design. Fix: separate owners for responses and links before it is wired.

**M15. Sign-off identity allows several sign-offs per outcome.** KNOWN EX-12 (`docs/proposed/contexts/examinations.md:483`). Live.
`Examinations/Aggregates/ExaminationSignOff.cs:66` keys by `SignOffId`. Rule: aggregate-design (identity enforces uniqueness).
Two requests with different IDs both commit. The inline list of unresolved items is also KNOWN (EX-10). Fix: key by examination and outcome.

**M16. ProgramReadiness never ends.** KNOWN `docs/proposed/contexts/readiness.md:253`. `Readiness/Aggregates/ProgramReadiness.cs:245-318`.
Every run and decision appends to one stream, and `ReadinessHistory.ReadAsync` replays it again per call. Fix: the documented removal.

**M17. ReadinessGapPlan mixes plans, notes and decision uses without limit.** KNOWN `docs/proposed/contexts/readiness.md:254`.
`Readiness/Aggregates/ReadinessGapPlan.cs:144-190`. Fix: separate note and plan-revision owners.

**M18. TypeIEntryDecided embeds an uncapped gap list.** NEW, live, high confidence.
`Readiness/Aggregates/TypeIEntryDecision.cs:59-68` copies full gap views into the event with no count or byte check.
Rule: event-design (bounded payload). Most other events in scope have a 48 KiB check or use content references. Fix: store a content reference and digest.

**M19. SystemDescription never ends.** KNOWN `docs/proposed/contexts/system-description.md:305`. `SystemDescription/Aggregates/SystemDescription.cs:47-70`.
Commands with no change still append a fact, and the authority content keeps hashes of all versions and is rewritten each time, so storage grows quadratically.
Keying by `DescriptionId` allows several lines per program. Fix: the documented split; return the recorded result for no-op commands.

**M20. AuditorRequest holds an unlimited roster.** KNOWN AC-02, `docs/proposed/contexts/auditor-collaboration.md:437`.
`AuditorRequests/Aggregates/AuditorRequest.cs:244-347`. Responses, comments, selections, edits and resolve/reopen cycles share one stream; closed is not terminal.

**M21. AuditorResponse is unbounded.** NEW, live. `AuditorRequests/Aggregates/AuditorResponse.cs:205-270`.
Draft, submit, reject and revise can repeat without limit, and each resolve/reopen cycle adds grant and settle facts after disposition.
Rule: aggregate-design (bounded work after a terminal state). Fix: cap versions; keep uses on a separate owner.

**M22. AuditPackageManifest holds five lifecycles.** KNOWN AC-04 and AC-05 (`docs/proposed/contexts/auditor-collaboration.md:439-440`).
`AuditPackages/Aggregates/AuditPackageManifest.cs:146-208`. Versions, builds, validations, disclosures and deliveries all append to it, with no terminal state.

**M23. AuditPopulation rewrites its full state and then hits a dead end.** Boundary KNOWN AC-03 (`auditor-collaboration.md:438`); the dead end is NEW. Live.
`AuditPopulations/Services/AuditPopulationContent.cs:135-141`. All rows, all frozen versions with their rows, amendments and exports form one body,
rewritten per command.
- Sequence: freeze and amend until the body passes 16 MiB; then freeze, reconcile, classify and export are all refused, with no way to shrink it.
- Rule: aggregate-design (bounded state). Fix: one owner per frozen version, rows by reference, and an admission limit with headroom.

#### Major: authority, services and queries

**M24. Advisory reads decide examination facts with no pending state.** KNOWN in part (EX-13 and open questions in `docs/proposed/contexts/examinations.md`).
`Examinations/Handlers/CreateExaminationEngagementHandler.cs:29-41` (entry decision, contacts); `RecordManagementRepresentationLetterHandler.cs:76-84`
(assertion status); `Examinations/Rules/ExaminationSignOffSourceValidator.cs`; `FreezeTypeIBaselineHandler.cs` and `AmendTypeIBaselineHandler.cs` (many live sources).
- Rule: validation-authority (an advisory read never completes an operation). The source can change between the read and the save.
- Fix: bind immutable source versions where that is enough; otherwise record a pending request and wait for the owner's committed answer.

**M25. Delivery does not recheck whether the evidence may be disclosed.** KNOWN AC-08 (`auditor-collaboration.md:443`). Live.
`AuditorRequests/Handlers/DeliverAuditResponseHandler.cs` has no artifact availability check; `AuditPackages/Handlers/RecordAuditPackageDeliveryHandler.cs:77-83`
verifies archive bytes only.
- Sequence: draft or validate, the source artifact is quarantined, delivery is still recorded. Rule: validation-authority.
- Fix: a permission from the artifact owner that covers the transfer.

**M26. A parent decides over every child.** KNOWN RD-07 (`docs/proposed/contexts/readiness.md:230`) and `auditor-collaboration.md:76-83, 121-124`. Live.
`AuditorRequests/Handlers/ResolveAuditorRequestHandler.cs:139-148`, `AuditorRequests/Processes/AuditorRequestResolutionProofs.cs`, and the readiness decision process.
Each authorize step hydrates all comments and selections again, so cost is roughly children squared. Rule: aggregate-design and CV-13.

**M27. The daily readiness run loops every program in one command.** NEW, live, high confidence.
`Readiness/Handlers/RunDailyReadinessAssessmentsHandler.cs:30-58`, nested dispatch and early return at `:47-50`.
- Rule: command-design (bounded page plus one queued command per owner).
- Sequence: one program fails; every later program in the tenant gets no assessment until it is fixed, because each retry stops at the same one.
- Fix: queue one command per program, one page at a time.

**M28. Type I entry decisions are read by scanning the tenant.** NEW, live, high confidence.
`Readiness/Readers/TypeIEntryDecisionReader.cs:22-48`. It reads the whole area, hydrates each decision, and throws past 10,000 (`:12, :37`).
`Readiness/Handlers/DecideTypeIEntryV3Handler.cs:69` uses it while deciding.
- Consequence: one tenant-wide limit disables both listing and deciding. Two concurrent decisions can both name the same predecessor.
- Rule: query-design (read model, bounded paging); validation-authority. Fix: a projection by program, and a program-level owner for "current" if it must be unique.

**M29. Two sources of truth for Type I entry.** NEW, medium confidence.
`Examinations/Handlers/CreateExaminationEngagementHandler.cs:30-33` reads the legacy `ProgramReadiness` decision; `DecideTypeIEntryV3` writes `TypeIEntryDecision`, which that check ignores.
- Consequence: an approval recorded through V3 does not allow an engagement, and a V3 refusal does not stop one.
- Medium because I did not confirm whether a cut-over step is planned. Fix: read one authority.

**M30. Queries hydrate aggregates and replay history.** NEW as a group, live, high confidence. Rule: query-design (serve queries from read models; keep hydration in the write path).
- Examinations: `GetExaminationEngagementHandler.cs:26`, `GetTypeIBaselineHandler.cs:83,143`, `PreviewTypeIBaselineHandler.cs:44`, `GetExaminationHandler.cs:19,23` (dormant).
- Readiness: `ListReadinessAssessmentsHandler.cs:23-24` (loads all, pages in memory), `ListReadinessGapsHandler.cs:40`, `GetReadinessAssessmentHandler.cs:31`,
  `ListReadinessAnnotationsHandler.cs:29-30`, `ListTypeIEntryDecisionsHandler.cs:23`, `ListTypeIEntryDecisionsV2Handler.cs:16`, `GetReadinessAssessmentV2Handler.cs:13`, `GetTypeIEntryDecisionHandler.cs:13`.
- SystemDescription: `GetSystemDescriptionHandler.cs:25,28`, `ListSystemDescriptionVersionsHandler.cs:40,50`, `PreviewSystemDescriptionImpactHandler.cs:33,42`, `Readers/SystemDescriptionReader.cs:84`.
- AuditorRequests: `GetAuditorRequestHandler.cs:21`, `ListAuditorRequestsHandler.cs:78` (each request and all its children, up to 200 requests),
  `ListRequestResponsesHandler.cs:35,39`, `GetSampleSelectionHandler.cs:59`. The directory stores identity only.
- AuditPackages: `GetAuditPackageHandler.cs:13`, `ListAuditPackagesHandler.cs:66` (up to 200 full replays), `Services/AuditPackageDirectoryReadConsistency.cs:45`.
- Handler names are under each feature's `Handlers/`. Fix: project the full view; page in the store.

**M31. Package validation records a temporary outage as a permanent blocking finding.** NEW, live, medium confidence on severity.
`AuditPackages/Handlers/ValidateAuditPackageHandler.cs:52-63` turns any source failure into `frozen_source_mismatch` and also records `archive_content_unavailable`.
`RecordAuditPackageDeliveryHandler.cs:80-83` treats that same code as transient.
- Rule: event-design (a fact must be true); query-design (unavailable is not a negative answer).
- Consequence: an immutable false failure. Recovery needs a new validation key. Fix: return a retryable error when the source is unavailable.

#### Minor

- **m1. Envelope data repeated in events.** Examinations events carry tenant, subject, revision, actor, `OccurredAt` and often a `State` snapshot; the auditor features do the same plus `OperationProvenance`. Rule: event-design. KNOWN in part.
- **m2. Assertion can be signed before approval** (dormant). `Examinations/Aggregates/ManagementAssertion.cs:185-203` does not check for `approved`; once signed it can never be approved, and the letter requires `approved`.
- **m3. Examination closure reactor has no refusal path** (dormant). `Examinations/Reactors/ExaminationClosureReactor.cs:19-32` returns the command's failure, which would hold the tenant checkpoint. `CloseExaminationHandler.cs:28` reads the raw stream.
- **m4. Examination setters that change nothing** succeed without recording the command ID, so reuse with other intent is not detected (dormant).
- **m5. `AuditPopulationGeneratedV4` records a collection request** as a completed generation. `AuditPopulations/Aggregates/AuditPopulation.cs:80`. Rule: event-design.
- **m6. `AppendUnqualifiedAsync` has no operation or actor binding** and no lost-reply recovery. `AuditPopulations/Models/AuditPopulationMutations.cs:251-285`. KNOWN in the code comment at `:251`.
- **m7. Validation override can never succeed.** `AuditPackages/Rules/AuditPackageRules.cs:321` needs `OverrideAllowed`; `ValidateAuditPackageHandler.cs:61` always sets false.
- **m8. Validation is not tied to one build.** `RecordAuditPackageDeliveryHandler.cs:77` takes the latest build, which may be newer than the validation; the archive is rechecked at delivery. KNOWN AC-07.
- **m9. A quarantined package build records no failure fact**, so the view stays "building". `AuditPackages/Processes/AuditPackageBuildProcess.cs:33-36`. A new build key recovers. KNOWN AC-05.
- **m10. A quarantined delivery recording stays "delivery_pending"** with no compensation. `AuditPackages/Processes/AuditPackageDeliveryRecordingProcess.cs`.
- **m11. Auditor requests accept any examination ID.** `AuditorRequests/Rules/AuditorRequestRules.cs:89` checks only for empty; the handler (`RecordAuditorRequestHandler.cs:69-90`) does no examination read. The docs require an open examination.
- **m12. Raw stream replays repeat aggregate logic.** `AuditorRequests/Processes/AuditorChildMaterializationReplay.cs:73,122`, `AuditorResolutionReplay.cs:92`, `AuditPopulations/Models/AuditPopulationSources.cs:183`, `SystemDescription/Projections/SystemDescriptionSnapshotSources.cs:99`.
- **m13. Permanent source failures in auditor reactors hold the tenant checkpoint** with no intervention path. `AuditorRequests/Reactors/AuditorRequestResolutionReactor.cs:68`, `AuditorRequests/Services/AuditorRequestReactorSources.cs:49,54`.
- **m14. System description approval uses a snapshot, not a live source permission.** KNOWN: `SystemDescriptionApprovalQualification` says the permit protocol is not implemented.
- **m15. Directory misses are reported as NotFound without checking the source.** `PreviewTypeIBaselineHandler.cs:60`, `FreezeTypeIBaselineHandler.cs:60`, `AmendTypeIBaselineHandler.cs:61`. A just-created engagement can look missing. Rule: query-design.
- **m16. Sign-off equality includes the approver's display name and time.** `Examinations/Aggregates/ExaminationSignOff.cs:77-80`. The handler looks up the existing sign-off first, so only concurrent first attempts conflict.

#### Checked and not reported

- A second, different sign-off is a no-op on `Examination.Close`: intended under EX-12.
- The engagement projector writes rows and checkpoint atomically.
- Readiness plan, run and decide, system description, auditor request and package commands use `NativeOperationExecutor`, which checks for a retry first.
- The system description export process records failure and is safe to retry.

### (c) Not read, or read only in part

- Readiness: ReadinessDecisionAdmission, ReadinessVerifier, ReadinessDecisionProofs, ReadinessDecisionRules, DirectoryReadinessSourceReader, ReadinessAssessmentCalculator, ReadinessProjectionReadConsistency.
- Examinations: about 20 `*TypeIBaselineSourceContributor` files, CommitmentTypeIBaselineSourceReader, PublishedTypeIBaselinePreviewReader, TypeIBaselinePreviewReader.
- AuditPackages: archive builder and verifier, validation helpers in AuditPackageRules, the end of AuditPackageSourceVerifier.
- AuditPopulations: AuditPopulationHistory/ReplayCut, AuditPopulationExportDocument, PopulationDigestProjection; AuditPopulationContent in part.
- AuditorRequests: AuditorRequestRules, AuditorContent, the comment and selection materialize handlers, the settle handler, and the review and revise response handlers, all in part.
- SystemDescription: the end of SystemDescriptionContent, and the renderer.
- Authorizers: not audited. Marker interfaces map to `AccessControl/Authorizers/ClientManagementMutationAuthorizer.cs:40` and `Programs/Authorizers/ProgramManagementAuthorizer.cs`, but I did not check each request in scope, so request-authorization is not covered.
- Test projects: only targeted searches.


---

## Portia audit: AccessReviews, PolicyDistribution, AdvisorCollaboration, Work, Snapshots, Exports

Read by source inspection only. No build, test or runtime check was run. Paths are relative to
`src/Badger.Core/Features/` unless they start with `docs/`, `src/` or `test/`.

Counts: 22 aggregates (7 OK, 8 VIOLATION, 7 UNCERTAIN); 0 Blocker, 20 Major, 15 Minor.

### (a) Aggregates

T = tenant. "Own churn" means only changes to the same fact append, with no hard cap.

| Aggregate (file) | Named invariant | Stream ID | Bound (count / size / replayed state) | Verdict |
|---|---|---|---|---|
| AccessReviews/Aggregates/AccessPopulation.cs | One attested observation of one system instance; immutable once accepted | T/access-populations/population | Draft Record has no count cap and no abandon; facts in one content object with no item cap found | UNCERTAIN, KNOWN external-access-governance.md. Settle with: an import row cap and a draft-revision cap |
| .../AccessPrincipalClassification.cs | Current classification of one subject in one population | T, population, subject | Own churn | OK |
| .../AccessPopulationException.cs | One accepted population exception | T, exception | One event | OK |
| .../AccessExpectation.cs | One expectation line: proposal, approval | T, root expectation | Every successor proposal, approval and exception, forever | VIOLATION (M4) |
| .../AccessReviewCampaign.cs | Launch once, complete once | T, campaign | One fact per decision batch plus completion accept/cancel cycles | VIOLATION (M5) |
| .../AccessReviewItem.cs | One item's decision and remediation | T, campaign, item | Reassign, change, exception, verify and batch hold/settle/cancel uncapped; closes with the campaign | UNCERTAIN. Settle with: a cap, or an accepted statement that this is own churn. See m1 |
| .../AccessReviewDecisionBatch.cs | One batch reaches one outcome | T, batch | At most 3 facts | OK |
| Snapshots/Aggregates/ImmutableSnapshot.cs | A scope manifest freezes once | T, snapshot | One event | OK (see m12) |
| .../PopulationSnapshot.cs | A population freezes once | T, snapshot | One event, at most 500 inline rows | OK |
| .../PopulationSnapshotChunk.cs | One storage chunk is stored once | T, snapshot, index | One event, at most 1024 rows / 32 KB | OK |
| AdvisorCollaboration/Aggregates/AdvisorHandoff.cs | One handoff's selection and lifecycle | T, program, handoff | One fact per feedback, plus uncapped revise/ready cycles; selection capped at 100 | VIOLATION (M6) |
| .../AdvisorFeedbackThread.cs | One feedback entry and its resolution | T, handoff, feedback | Corrections and responses uncapped, also after resolution | VIOLATION (M7) |
| PolicyDistribution/Aggregates/AcknowledgementWording.cs | One current wording per tenant | T/acknowledgement-wording/T | Own churn, 4000 chars | OK |
| .../PolicyCampaignParticipant.cs | One person's outcome in one campaign | T, campaign, person | One ack and one completion; waivers and closure use/settle generations uncapped | UNCERTAIN. Settle with: a waiver and closure-attempt cap |
| .../PolicyDistributionCampaign.cs | One fixed audience and one closure | T, campaign | One fact per participant result, per amendment, per closure attempt | VIOLATION (M8) |
| .../TrainingRequirement.cs | One requirement's current version | T, requirement | Own churn, no retirement | UNCERTAIN. Settle with: a retirement rule |
| Exports/Aggregates/ClientExport.cs | One export of one frozen source reaches one delivery | T/client-exports/export | 32 builds, 32 deliveries per package, 48 KB per event; each event repeats the whole state | VIOLATION (M20) |
| Work/Aggregates/WorkItemAssignment.cs | One assignee for one work item; escalated once | T, v5(program, item) | Own churn; no end when the source work ends | UNCERTAIN. Settle with: a terminal rule when source work closes |
| .../WorkDigestPreference.cs | One member's digest setting | T, member | Every set appends, including no-ops | UNCERTAIN (m8). Settle with: not appending no-ops |
| .../WorkDigestDispatch.cs | One digest per member-week | T/work-digest-dispatches/member | Every week forever in one member stream | VIOLATION (m2); replaced in the live sweep |
| .../WeeklyWorkDigest.cs (+ .Delivery.cs) | One digest per member-week | T, v5(member, week) | Attempts and window capped; terminal | UNCERTAIN: bounded, but two protocols write the same stream (m3) |
| .../LegacyWorkAssignmentLedger.cs | None; program-wide legacy history | T, program | Unbounded, read-only now | VIOLATION (m2), and a read cost (M14) |


### (b) Findings: Major

**M1. One command saves several aggregates through PopulationSnapshotFreezer.** KNOWN in part (class comment justifies the chunk loop; nothing justifies the third save). High confidence.
- Where: Snapshots/Projections/PopulationSnapshotFreezer.cs:107-121, then AccessReviews/Handlers/AcceptAccessPopulationHandler.cs:106→120, LaunchAccessReviewCampaignHandler.cs:283→151, CompleteAccessReviewCampaignClosureHandler.cs:238→128.
- Rule: command-design, one aggregate save per handler execution; a save inside a helper counts.
- Sequence: chunks save (up to 8192), the snapshot saves, then the campaign or population append fails or loses a race.
- Consequence: an orphan frozen snapshot, and a retry that depends on rebuilding identical rows (M2).
- Fix: make the freeze its own durable operation with its own ID; the owner command then references a snapshot that is already committed.

**M2. A launch retry can be refused forever after a partial commit.** NEW. High confidence on the path; not reproduced.
- Where: LaunchAccessReviewCampaignHandler.cs:245-300; Snapshots/Aggregates/PopulationSnapshot.cs:198-211.
- Rule: command-design, a retry after an unknown commit must converge.
- Sequence: the snapshot commits under the campaign ID; the campaign append fails; a classification, person correlation or expectation changes; the client retries the same command.
- Consequence: the rows are rebuilt from current state, the digest differs, and `PopulationSnapshot.Replay` returns Conflict each time. That campaign ID is unusable; a new ID works.
- Fix: on retry, load the committed snapshot for that ID and launch from its rows.

**M3. A committed scope freeze is re-validated before its retry is recognised.** NEW. High confidence on order, medium on how often state changes.
- Where: Snapshots/Projections/ScopeSnapshotFreezer.cs:61-122, before the save at :127.
- Rule: command-design, look up the operation ID on the hydrated owner before advisory checks.
- Sequence: the freeze commits, the reply is lost, then the boundary stops being visible (:79) or the projection is rebuilding; the client retries.
- Consequence: 404 or 409 for work that succeeded.
- Fix: hydrate `ImmutableSnapshot` by request ID first and return its registration if intent and actor match.

**M4. AccessExpectation holds every successor and every exception.** KNOWN: docs/proposed/contexts/external-access-governance.md (exceptions get their own aggregate). High.
- Where: AccessReviews/Aggregates/AccessExpectation.cs:134, 164, 190.
- Rule: aggregate-design, independent lifecycles get their own stream.
- Sequence: each renewal proposes a successor and each exemption adds a fact to the root line.
- Consequence: replay grows for the life of the expectation; unrelated exemptions contend on one revision.
- Fix: one stream per exception and per proposed version; derive the list.

**M5. AccessReviewCampaign is a ledger of decision batches.** KNOWN: same doc. High.
- Where: AccessReviewCampaign.cs:233, 268-280, 298.
- Rule: aggregate-design / CV-13, a parent is not a per-child ledger.
- Sequence: each bulk decision appends `AccessReviewDecisionBatchAdmitted`; each refused completion appends accept and cancel facts.
- Consequence: unbounded stream, and reviewers on different items conflict on the campaign revision.
- Fix: admit the batch on its own stream against a fixed campaign witness.

**M6. AdvisorHandoff records every feedback entry.** KNOWN: docs/proposed/contexts/advisor-collaboration.md. High.
- Where: AdvisorCollaboration/Aggregates/AdvisorHandoff.cs:314-325 (also revise :260 and ready :276 cycles).
- Rule: aggregate-design, no inbox on the parent.
- Sequence: each posted feedback appends to the handoff before the thread exists.
- Consequence: unbounded growth until closure, and consultants contend on one revision.
- Fix: post on the feedback stream, as the doc's `AdvisorFeedback` model does.

**M7. AdvisorFeedbackThread grows without limit, also after resolution.** KNOWN: same doc ("does not accumulate replies"). High.
- Where: AdvisorFeedbackThread.cs:124 (`PrepareWrite` does not check resolution), :180, :199.
- Rule: aggregate-design, bounded stream; nothing appends after a terminal state.
- Sequence: resolve the feedback, then keep correcting or responding.
- Consequence: unbounded replay; "resolved" is not an end.
- Fix: one stream per reply; a correction is a new linked entry.

**M8. PolicyDistributionCampaign records every participant outcome.** KNOWN: docs/proposed/contexts/policies.md:171, docs/proposed/reviews/policy-campaign-boundaries.md. High.
- Where: PolicyDistribution/Aggregates/PolicyDistributionCampaign.cs:342-356; also amendments :316, :336 and closure cycles :362, :382.
- Rule: aggregate-design / CV-13.
- Sequence: each acknowledgement, completion or waiver appends to the campaign at an expected revision.
- Consequence: events grow with the audience, and unrelated people conflict when acknowledging.
- Fix: decide the outcome on `PolicyCampaignParticipant`; project totals.

**M9. Completion and closure decisions need every child.** KNOWN: external-access-governance.md:240-258 and policy-campaign-boundaries.md (both leave the design unresolved). High.
- Where: CompleteAccessReviewCampaignHandler.cs:125-176; CompleteAccessReviewCampaignClosureHandler.cs:190-247; PolicyDistribution/Handlers/CloseCampaignHandler.cs:130-161; CompletePolicyCampaignClosureHandler.cs:201-241. The access-review batch cancellation (CompleteAccessReviewDecisionBatchCancellationHandler.cs:163) also reads each selected item.
- Rule: CV-13, a write decision must not require every child; no unbounded manifest in one content object.
- Sequence: completing a campaign hydrates every item or participant and writes one manifest of all of them.
- Consequence: cost and failure odds rise with campaign size; one moved child cancels the attempt.
- Fix: needs the owner decision the docs already list as open.

**M10. The closure fence settles every participant in one handler execution.** NEW. High.
- Where: PolicyDistribution/Processes/PolicyCampaignClosureFences.cs:78-90.
- Rule: command-design, one save per execution; reactor-design, no unbounded child loop in one step.
- Sequence: a closure is superseded; the receiver sends the abort, then one settlement per participant over the bus, inside one request.
- Consequence: a large audience can exceed the handler's time; each retry repeats the loop from the start. Settlement IDs are stable, so repeats do not duplicate facts.
- Fix: return Superseded and let a process settle one participant per step.

**M11. Each acknowledgement hydrates the whole campaign audience.** NEW. High.
- Where: PolicyDistribution/Rules/PolicyParticipantAdmission.cs:76 → Services/CampaignSource.cs:82-101 (also the refusal path in AcknowledgePolicyHandler.cs:112).
- Rule: CV-13 and aggregate-design, a decision loads only what it needs.
- Sequence: one person acknowledges; the handler re-reads campaign history and hydrates every participant. A revision conflict repeats it, up to 4 attempts.
- Consequence: total work is quadratic in audience size, worst when many people acknowledge at once.
- Fix: load the campaign and the one participant.

**M12. Expectation reads replay a tenant's whole event pattern.** NEW. High.
- Where: AccessReviews/Readers/AccessExpectationsReader.cs:74, 137, 153. Reached from propose, approve, exempt, list, GetAccessVarianceHandler.cs:61 and GetAccessReviewCoverageHandler.cs:156 (once per instance).
- Rule: query-design, no event replay to serve a request.
- Sequence: any of those requests reads expectation events from the start of the tenant.
- Consequence: latency grows with tenant history; coverage multiplies it by instance count.
- Fix: an expectation projection for reads, and a deterministic uniqueness owner for the write checks.

**M13. Queries hydrate campaigns and all their children, then page in memory.** NEW. High.
- Where: PolicyDistribution/Handlers/GetCampaignHandler.cs:21, ListCampaignParticipantsHandler.cs:36, ListCampaignAmendmentsHandler.cs:20; AccessReviews/Handlers/GetAccessReviewCampaignHandler.cs:74, ListAccessReviewCampaignsHandler.cs:92, ListAccessPrincipalsHandler.cs:57; AdvisorCollaboration/Handlers/ListAdvisorFeedbackHandler.cs:95-116 (up to 201 threads per page).
- Rule: query-design, queries read projections.
- Sequence: a one-page participant request hydrates every participant.
- Consequence: page size does not bound the work.
- Fix: serve from the directories, with a freshness check. Queries that hydrate a single owner are in m4.

**M14. Every work-queue read is an unbounded N+1 hydration.** NEW (the digest enumeration part is KNOWN: work-queue.md). High.
- Where: Work/Readers/WorkQueueReader.cs:264-271; Work/History/LegacyWorkAssignmentHistory.cs:46; unpaged results at Work/Handlers/ListWorkHandler.cs:75, ListWorkRemindersHandler.cs:61, GetWorkDigestHandler.cs:59; digest scan at Work/Readers/WorkDigestContentReader.cs:113.
- Rule: query-design, bounded pages from projections.
- Sequence: for each candidate the reader hydrates the assignment and its history; for each unassigned one it re-reads the entire program legacy ledger. Single-item commands use the same reader (`FindAsync`, :145).
- Consequence: cost is items × ledger length, per request and per member in the weekly sweep.
- Fix: project assignment state, read the legacy ledger once (or migrate it), and page the list.

**M15. A quarantined process has no alert and no repair path.** NEW. High confidence on the missing surface within `src`; alerts defined outside the repo were not checked.
- Where: Processes/Processes/ProcessDriver.cs:126, 146, 172; ProcessRecord.cs:87. Reactors ignore the outcome: AccessReviewLaunchFanOutReactor.cs:63, AdvisorFeedbackMaterializationReactor.cs:54, PolicyCampaignClosureReactor.cs:61, PolicyParticipantResultReactor.cs:35, AccessReviewCompletionReactor.cs:74, AccessReviewBulkAdmissionReactor.cs:72.
- Rule: reactor-design, a terminal refusal needs an owned resolution.
- Sequence: a receiver gets a non-transient error while aborting, or content fails its integrity check; the record goes to Quarantined, which the sweep treats as finished.
- Consequence: a policy campaign stays sealed and refuses every acknowledgement (CampaignRules.cs:127); held review items stay held; admitted feedback or results never appear although the caller got 202. Only a note inside the record says why.
- Fix: log and count quarantines, list them for operators, and add an authorised resume/abort command.

**M16. ListAdvisorFeedback silently omits admitted feedback.** NEW. High.
- Where: ListAdvisorFeedbackHandler.cs:114-120.
- Rule: query-design, do not hide known-pending data.
- Sequence: feedback is admitted on the handoff but its thread is not materialised yet.
- Consequence: the list looks complete. An entry that appears later, before the caller's cursor, is skipped; after a quarantine (M15) it never shows.
- Fix: return it with a pending status.

**M17. An ambiguous digest send is retried automatically.** KNOWN conflict between docs. High on the code; the owner must confirm which doc rules.
- Where: Work/Processes/WeeklyWorkDigestProcessor.cs:40-44 → Work/Aggregates/WeeklyWorkDigest.Delivery.cs:45 → Work/Rules/WorkDigestDispatchRules.cs:147-162.
- Rule: reactor-design, an unknown external effect is held, not repeated. docs/proposed/decisions/r2-weekly-work-digest-delivery.md: "Never automatically resend it"; work-queue.md WQ-02 says that decision supersedes the earlier choice.
- Against: docs/proposed/requirement-coverage.md:173 asks for automatic retry, and test/Badger.Tests/Features/Work/Tests/WorkDigestDispatchProcessorTests.cs (`ShouldAutomaticallyRetryUnknownDelivery...`) covers it deliberately on the older processor.
- Sequence: the SMTP relay accepts, the connection drops, the next poll sends again.
- Consequence: duplicate emails; the SMTP adapter does not deduplicate.
- Fix: leave `unknown` for an operator, and correct the coverage ledger.

**M18. Digest status and operator retry use a stream the live sweep no longer writes.** NEW. High.
- Where: Work/Handlers/GetWorkDigestDispatchStatusHandler.cs:33 and Work/Services/WorkDigestRetryOperations.cs:51, 81 use `WorkDigestDispatch`; Work/Processes/WorkDigestDispatchSweep.cs:40, 80 writes `WeeklyWorkDigest`.
- Rule: query-design, truthful absence; reactor-design, a working intervention path.
- Sequence: a digest goes `unknown`; IT opens its status, then authorises a retry.
- Consequence: status says "not_scheduled" and the retry is always refused. If M17 is fixed by holding, nobody can release the hold.
- Fix: point both at `WeeklyWorkDigest.ForDelivery`.

**M19. Automatic overdue escalation never runs.** NEW. High: a search of all `src` C# files finds only the class and a use of its ID constant.
- Where: Work/Services/WorkEscalationSweep.cs:11. No service registration and no background service; the digest sweep has both.
- Rule: reactor-design, required time-based work needs a running owner. work-queue.md:46 and WQ-01 require escalation at 7 days.
- Sequence: an item passes 7 days overdue.
- Consequence: nothing happens unless a person escalates it. Tests construct the sweep directly, so they pass.
- Fix: register and host it, after M14, since it uses the same scan; see also m7.

**M20. Every ClientExport event carries the full accumulated state.** KNOWN in part: docs/proposed/contexts/exports.md:96-114 specifies compact events. High on the code; latent, because `RequestClientExport` has no handler and no export route was found in `Badger.Host.Api/Program.cs`.
- Where: Exports/Aggregates/ClientExport.cs:134, 185, 223, 272.
- Rule: event-design, a fact is not a mutable state snapshot.
- Sequence: a built export records several `not_delivered` rationales (up to 4000 characters each); the next event would exceed 48 KB.
- Consequence: every later delivery is refused, so the export can never finish. The 20,000-record limit is also unreachable under 48 KB.
- Fix: record only what changed, and keep the inventory as an immutable content reference.

### (b) Findings: Minor

- **m1. Access review items append after verification.** NEW. AccessReviewItem.cs:269 onward: `RecordChange`, `Verify`, `RecordException` and `Reassign` do not check `_verified`; decisions do (:261, :317, :356). Rule: aggregate-design, terminal state. Fix: refuse, or document verification as non-terminal. Medium.
- **m2. Superseded unbounded streams remain.** KNOWN: work-queue.md "Superseded owners". `WorkDigestDispatch` (all weeks in one member stream) and `LegacyWorkAssignmentLedger` (whole program). Nothing found appends to them in normal operation, but both are still read. Fix: migrate, then delete. High.
- **m3. Two protocols share the WeeklyWorkDigest stream, and the unused one saves up to 200 aggregates per command.** NEW. Work/Handlers/ScheduleWeeklyWorkDigestHandler.cs:107-135. It breaks the one-save rule, but the frozen page plan makes it replay-safe and no dispatcher was found for it or for `DeliverWeeklyWorkDigest` / `RecordWorkDigestDelivery`. Fix: remove it, or dispatch one command per member. High.
- **m4. Single-owner queries hydrate instead of reading a projection.** NEW. GetAccessPopulationHandler.cs:36, PreviewAccessPopulationHandler.cs:27, PreviewBulkAccessDecisionHandler.cs:58, GetTrainingRequirementHandler.cs:27, GetAcknowledgementWordingHandler.cs:17, GetAdvisorRequestHandler.cs:57, GetAdvisorSharedSourceHandler.cs:50, PreviewAdvisorHandoffHandler.cs:70, GetWorkDigestPreferenceHandler.cs:20, ListProgramSnapshotsHandler.cs:37. Rule: query-design. The snapshot verify and regenerate queries hydrate to prove integrity; I do not count them. High.
- **m5. 404 without evidence of absence.** NEW. Snapshots/Handlers/GetSnapshotHandler.cs:47 (no row and no minimum revision supplied), ListAccessExpectationsHandler.cs:26, ListAccessPopulationsHandler.cs:45. A just-created record can read as missing. Fix: return a retryable "not yet visible". High.
- **m6. Last week's digest never reaches an outcome.** NEW. WeeklyWorkDigestProcessor.cs:20-30 loads only the current week, so an in-flight, unknown or retry-pending digest is abandoned at rollover and the expiry branch (:46) is effectively unreachable. Nothing wrong is sent. Fix: close the prior week before scheduling. Medium-high.
- **m7. The escalation sweep swallows refusals.** NEW. WorkEscalationSweep.cs:52, 60, 71. No log or metric, and one exception ends the run for all remaining tenants. Latent while M19 stands. High.
- **m8. No-op preference changes append.** NEW. SetWorkDigestPreferenceHandler.cs:66; WorkDigestPreference.cs:94. work-queue.md says a change must differ from the current setting. The receipt does give exact retry evidence. High.
- **m9. An exact acknowledgement retry can be refused after the person's correlation changes.** NEW, and deliberate per a code comment. AcknowledgePolicyHandler.cs:85-123; similar order at ApproveCampaignWaiverHandler.cs:59. Re-checking authorisation on retry is allowed; re-checking business eligibility is not. Medium.
- **m10. Workforce audience changes never reach a campaign.** NEW. `AmendFromWorkforce` (PolicyDistributionCampaign.cs:323) has no handler or reactor. The work-item directory and projector do not handle its event either, so enabling it alone would drop joiners and can stall the projector. High on the missing caller, medium on the stall.
- **m11. Advisory reads of other owners are treated as final.** KNOWN: work-queue.md "Assignment admission", external-access-governance.md. Reviewer and remediation eligibility at launch (LaunchAccessReviewCampaignHandler.cs), assignee eligibility (Work/Models/WorkAssignmentOperations.cs:155-181). Access can be revoked between check and append. High.
- **m12. Events repeat envelope and derived data.** NEW. Native events carry their own tenant, IDs, stream, revision, actor and time; `SnapshotFrozen` stores the manifest, its canonical JSON and its hash. Rule: event-design. High.
- **m13. Digest events hold personal and item data.** KNOWN: work-queue.md. WeeklyWorkDigest.Delivery.cs:73 records up to 200 item keys and the recipient's email address permanently. High.
- **m14. Reactors loop over all children per event.** UNCERTAIN. AccessReviewBulkCancellationReactor.cs:70, AccessReviewBulkCancellationCompletionReactor.cs:65, AccessReviewBulkSettlementReactor.cs:95, AccessReviewCompletionSettlementReactor.cs:84. A failure repeats the loop from the start; command IDs looked stable. Would settle it: the maximum batch and campaign item counts.
- **m15. GetAccessReviewCoverage has no page.** NEW. GetAccessReviewCoverageHandler.cs:94-112 walks every instance in one request. High.

Checked and dropped: PORTIA220 on AdvisorHandoffListReadConsistency:40, ListTrainingRequirementsHandler:40, CampaignDirectoryReadConsistency:46, ListCampaignsHandler:42, WorkQueueReadConsistency:95 (I read these as bounded first-pending-event probes) and RecordClientExportBuildResultHandler.cs:101 (reads only its own bounded stream). Handlers on `NativeOperationExecutor` check the accepted operation before preparing, so their retry order is correct unless listed above.

### (c) Not read

- AccessReviews: SettleAccessReviewItemCampaignCompletionUse handler; tail of ExemptAccessRemediation; bulk and completion verifiers in Rules; most History files.
- PolicyDistribution: CampaignState, CampaignAdmissions, PolicyCampaignClosureVerifier, PolicyCampaignContent, PolicyCampaignReader, TrainingRequirementHistory and Rules, the recorder guard, tail of the waiver rule.
- AdvisorCollaboration: MarkReady and Revoke handlers; AdvisorNativeHistory; AdvisorContent/Authored; AdvisorRecordVersionResolver; AdvisorSharedSourceReader; both Fitz directories; tails of the feedback and handoff readers.
- Snapshots: SnapshotSourceCapture, SnapshotContentIdentity, PopulationContentIdentity, Cassie directories, PopulationSnapshotDirectoryReadConsistency.
- Work: WeeklyWorkDigestRules, WeeklyDigestNative/Sources, FitzKvWeeklyDigestSchedulePages, WorkPreferenceAggregateReader, WorkDigestContentComposer; the per-kind work services, projectors and directories for Boundary, Commitment, Control, Criterion, Evidence, Finding and Risk.
- Cross-cutting: most authorizers for these features, so request-authorization is largely unaudited here; JSON and host mapping; most docs/proposed/reviews files (delivery-snapshot-boundaries-review.md was only searched).


---

## Portia audit: Controls, Evaluations, Operations, Responsibilities, Evidence, Retention, Content, Artifacts, SourceUse, SourceFacts

Read-only audit by code reading. No build, test or git write was run. Paths are relative to `src/Badger.Core/Features/` unless they start with `docs/`, `src/` or `test/`.
Findings: 1 Blocker, 31 Major, 9 Minor. NEW = not recorded in the docs read; KNOWN = recorded or partly recorded, with the path.

### (a) Aggregates (18)

Responsibilities, Content, Artifacts, SourceUse and SourceFacts declare no aggregate. `SourceUseReservations` is a component inside other owners' streams. `ResponsibilitySet` is a plain model; its facts live on ControlDraft, Commitment and Boundary streams.

| Aggregate (file) | Invariant | Stream ID | Bound | Verdict |
|---|---|---|---|---|
| ControlDraft (`Controls/Aggregates/ControlDraft.cs`) | One control's governed version line: draft, review, approve, successor, retire | `{tenant}/controls/{controlId}`, v5 of tenant/program/identifier | None. Revise, review, successor and withdraw cycles, owner designation, and responsibility assign/revoke all append. Zero-change operations append too. Event size is checked. | VIOLATION (M10) |
| ControlEvaluation (`Evaluations/Aggregates/ControlEvaluation.cs`) | One evaluation's steps, submission and independent review | `{tenant}/control-evaluations/{evaluationId}` | At most 100 steps of 50 items, but step re-recording and review rounds are uncapped. Terminal: accepted. | VIOLATION (M14) |
| ControlEvaluationPlan (`Evaluations/Aggregates/ControlEvaluationPlan.cs`) | Ordered plan versions for one control | `{tenant}/control-evaluation-plans/{controlId}` | No cap, no terminal. Small reference-only events, low churn expected. | UNCERTAIN (m6) |
| TypeIIPeriod (`Operations/Aggregates/TypeIIPeriod.cs`) | One period: opening, range, close approval and freeze | `{tenant}/type-ii-periods/{periodId}` | At most 10,000 expected occurrences and 64 close snapshots. Amend/cancel/reject, generation and close validation are uncapped. | VIOLATION (M13) |
| ControlOccurrence (`Operations/Aggregates/ControlOccurrence.cs`) | One occurrence per control and business window | `{tenant}/control-occurrences/{id}`, derived from the window | Attest, return, correct is uncapped. Terminal: approved/accepted/action_requested/deferred/cancelled. | VIOLATION (M14, M16) |
| TypeIIObservationCalendar (`Operations/Aggregates/TypeIIObservationCalendar.cs`) | No overlapping live period ranges in one program | `{tenant}/type-ii-observation-calendars/{programId}` | None. Every opening, amendment and settlement in the program's life appends; no rollover. | VIOLATION (M12) |
| ControlOperatingPlan (`Operations/Aggregates/ControlOperatingPlan.cs`) | One pending plan at a time per control | `{tenant}/control-operating-plans/{PlanLineOf}` | No cap, low churn expected. No way to end a pending plan except approval. | VIOLATION (M15); bound UNCERTAIN (m6) |
| EvidenceSupport (`Evidence/Aggregates/EvidenceSupport.cs`) | One assertion, active or withdrawn | `{tenant}/evidence-support/{supportId}` | 2 facts | OK |
| ArtifactDownloadGrant (`Evidence/Aggregates/ArtifactDownloadGrant.cs`) | One download decision | per command | 1 fact | OK as a shape; no production caller (M3) |
| EvidenceRedaction (`Evidence/Aggregates/EvidenceRedaction.cs`) | One lineage: prepare, then independent approval or rejection | `{tenant}/evidence-redactions/{id}` | Repeated Prepare is uncapped until review. Event size is checked. | VIOLATION (M14) |
| EvidenceArtifact (`Evidence/Aggregates/EvidenceArtifact.cs`) | Artifact identity, inspection state, handling class | `{tenant}/evidence-artifacts/{artifactId}`, v5 of SHA-256 | None. One event per download; handling-class changes uncapped. | VIOLATION (M3) |
| EvidenceRequest (`Evidence/Aggregates/EvidenceRequest.cs`) | One request: open, then fulfilled or cancelled | `{tenant}/evidence-requests/{IdentityOf}` | Business facts are bounded, but source-use grant/settle facts append after fulfilment without limit. | VIOLATION (M11) |
| EvidenceHandlingPolicy (`Retention/Aggregates/EvidenceHandlingPolicy.cs`) | Current handling policy for one artifact | `{tenant}/evidence-handling-policies/{IdFor}` | 32 revisions, but every event embeds the full history. | VIOLATION (M30, M9) |
| ArtifactRetentionBasis (`Retention/Aggregates/ArtifactRetentionBasis.cs`) | One retention basis | per artifact | 1 fact | OK |
| ArtifactEngagementHold (`Retention/Aggregates/ArtifactEngagementHold.cs`) | One hold, placed and released | per hold | 3 facts | Bound OK; retry VIOLATION (M1) |
| ArtifactLegalHold (`Retention/Aggregates/ArtifactLegalHold.cs`) | One legal hold, placed and released | per hold | 2 facts | OK |
| ArtifactDisposition (`Retention/Aggregates/ArtifactDisposition.cs`) | One disposition and its attempts | per disposition | 1 + 2x16 facts (58, 142) | Bound OK; authority VIOLATION (M18) |
| ArtifactDisclosure (`Retention/Aggregates/ArtifactDisclosure.cs`) | One disclosure: approve, deliver, revoke | per disclosure | 3 facts | Bound OK; retry and authority VIOLATION (B1, M1, M2) |

Checked and sound: `NativeOperationExecutor` retry ordering (replay or conflict is decided before preflight and again in the append), source-use authorize/settle handlers, the Type II range process, occurrence fan-out, evidence link/withdraw, evidence request open/fulfil/cancel, legal hold and retention basis commands, redaction commands (one save each).

### (b) Findings

#### Blocker

**B1. Disclosure is approved and recorded as delivered on advisory reads.** KNOWN (`docs/proposed/reviews/evidence-local-invariants.md`, "Actual release and disclosure"; `docs/proposed/contexts/evidence.md` EV-06). Confidence: high on code, medium on severity.
- Where: `Retention/Handlers/ApproveArtifactDisclosureHandler.cs:40-57`, `RecordArtifactDisclosureDeliveryHandler.cs:38-57`, `Retention/Readers/ArtifactDisclosureSourceReader.cs`.
- Rule: validation-authority, "an observation from another aggregate is advisory; successful advisory evidence alone never completes the operation."
- Sequence: load artifact and policy, recheck them, then commit on the disclosure stream. A quarantine or reclassification to `restricted` committed after the recheck does not stop the commit.
- Consequence: an approval or delivery fact can exist for content that was no longer shareable. There is no pending state to reject or compensate.
- Fix: record a requested disclosure, obtain a per-artifact release decision or fence from EvidenceArtifact, then record approved or refused.

#### Major: retry and identity

**M1. Exact retries of disclosure and engagement-hold commands return 409.** NEW, high.
- Where: `ApproveArtifactDisclosureHandler.cs:57` with `ArtifactDisclosure.cs:84-88`; `RevokeArtifactDisclosureHandler.cs:47` with `ArtifactDisclosure.cs:152-156`; `PlaceArtifactEngagementHoldHandler.cs:34` with `ArtifactEngagementHold.cs:78-83`; `ReleaseArtifactEngagementHoldHandler.cs:32` with `ArtifactEngagementHold.cs:149-154`.
- Rule: command-design and aggregate-design, a second use of an operation with the same intent and actor confirms.
- Sequence: commit succeeds, reply is lost, client retries. The handler passes a new `clock.GetUtcNow()` and the aggregate compares it with the stored time.
- Consequence: the caller is told the decision conflicts although it committed. The aggregate's own comment says an exact retry must resolve the original approval. I found no exact-retry test with an advanced clock.
- Fix: bind a CommandId and intent digest with `NativeAcceptance`; drop time from the comparison.

**M2. Retry lookup runs after current-state refusals.** NEW, high.
- Where: `ApproveArtifactDisclosureHandler.cs:40-50`, `RecordArtifactDisclosureDeliveryHandler.cs:38-49`, `Retention/Handlers/AssignArtifactHandlingPolicyHandler.cs:29-36`.
- Rule: command-design evaluation order, look up the operation in committed facts before advisory preflight.
- Consequence: a committed operation retried after the artifact changes gets a conflict instead of its original outcome.
- Fix: hydrate the owner and decide replay/conflict first.

**M6. Quarantine release cannot be retried or recovered.** NEW, high.
- Where: `Evidence/Handlers/ReleaseEvidenceArtifactQuarantineHandler.cs:71-76, 104-110`; `Evidence/Reactors/EvidenceArtifactInspectionEffectsReactor.cs:20-33`.
- Rule: command-design retry identity; reactor-design, a required effect needs a durable owner.
- Sequence: the release fact commits, then the inline storage move fails or the process stops. A retry compares `prior.RequestId` with `context.RequestId`, which Portia generates randomly because the command is not an `IIdentifiedRequest`, so it returns 409. The reactor handles only `EvidenceArtifactInspected`, not `EvidenceArtifactQuarantineReleased`.
- Consequence: the artifact reads as available while its bytes stay quarantined, with no supported recovery.
- Fix: put a CommandId on the request and move the storage effect to a reactor on the release fact.

#### Major: boundaries and stream growth

**M3. Downloads are logged on the artifact's own stream.** KNOWN in part (`docs/proposed/contexts/evidence.md` EV-03 and line 340 make member downloads audit entries). High.
- Where: `Evidence/Handlers/IssueArtifactDownloadHandler.cs:101-113`, `Evidence/Aggregates/EvidenceArtifact.cs:193-215`.
- Rule: aggregate-design, bound event count; a parent is not a ledger of independent actions.
- Sequence: each download appends `EvidenceArtifactDownloadIssued` with a random request ID that is never looked up, so retries append again.
- Consequence: unbounded replay, and every download changes the artifact revision and position. That refuses in-flight disclosure approvals, class changes and quarantine releases that carry an expected revision, and triggers M4.
- Fix: record downloads as audit entries, or use the existing but uncalled `ArtifactDownloadGrant`. Key later checks on content and handling facts, not on raw stream position.

**M4. Downloading or reclassifying an approved redacted copy makes its redaction unreadable.** NEW, high.
- Where: `Evidence/Services/EvidenceRedactionRead.cs:73-75, 86-88`; position source `Evidence/Services/EvidenceArtifactMetadataRead.cs:149, 161-166`.
- Rule: query-design, propagate a real conflict only; validation-authority, evidence must match the assumption it proves.
- Sequence: approval stores the derived artifact's stream position. The read requires that position to equal the current position. One download appends and moves it.
- Consequence: `GetEvidenceRedaction` returns a permanent, non-transient Conflict for a valid approval.
- Counter-evidence weighed: the comment at 71-72 says the exact observed source cut is retained on purpose. That justifies checking the cut, not requiring that nothing was appended afterwards.
- Fix: verify the approval against the prefix at its recorded position.

**M5. An artifact whose handling class ever changed cannot be prepared or approved for redaction.** NEW, high.
- Where: `Evidence/Models/EvidenceRedactionProofs.cs:317-353`.
- Rule: event-design, every reader of a stream must accept every fact its owner can raise.
- Sequence: the switch has no case for `ArtifactHandlingClassChanged`, so the default branch throws "impossible canonical lifecycle". The sibling reader, `EvidenceArtifactMetadataRead.cs:117`, does handle it.
- Consequence: redaction fails permanently for that artifact.
- Fix: add the case and a test that reclassifies before preparing.

**M9. Two owners hold the handling class.** KNOWN (`docs/proposed/contexts/evidence.md` EV-02 replaces `EvidenceHandlingPolicy`; the replacement is not done). High.
- Where: `EvidenceArtifact.cs:117-151`, `Retention/Aggregates/EvidenceHandlingPolicy.cs:113-114, 230-236`, `ArtifactDisclosureSourceReader.cs:59-67`.
- Sequence: assign a policy, then change the artifact's class. Policy assignment now always conflicts and every disclosure is refused.
- Consequence: only reverting the class recovers.
- Fix: complete EV-02 and keep the class on the artifact.

**M10. ControlDraft is unbounded and carries a second lifecycle.** KNOWN in part (`docs/proposed/contexts/control-environment.md` CE-02, line 660, moves responsibilities to ControlResponsibility). The growth and no-op appends are NEW. High.
- Where: `Controls/Aggregates/ControlDraft.cs:305-318` (zero-change), `307-454` (cycles), `456-468` (designation and responsibilities).
- Rule: aggregate-design, one invariant per stream; refusals and no-ops do not append.
- Sequence: an unchanged revision or designation under a new CommandId commits a `ChangeCount == 0` fact. Responsibility changes and proposals add to the same stream for the control's whole life.
- Consequence: `ControlReader.cs:91-115` replays the whole stream and reads at least three content bodies per fact, on every command and query.
- Fix: split responsibilities as CE-02 says, confirm no-ops without a fact, and set a limit or version-line rollover.

**M11. EvidenceRequest grows after it is terminal.** NEW, high.
- Where: `Evidence/Aggregates/EvidenceRequest.cs:236-261`.
- Rule: aggregate-design, include commands that append after a terminal state.
- Sequence: each corrective-action completion review that uses a fulfilled request adds a grant and a settlement.
- Consequence: a reservation ledger for other owners grows on a closed request.
- Fix: a fulfilled request is immutable, so cite the fulfilment fact and drop the hold; otherwise give each use its own stream.

**M12. TypeIIObservationCalendar never ends.** KNOWN (`docs/proposed/contexts/examinations.md` EX-06, line 631: aggregate removed). High.
- Where: `Operations/Aggregates/TypeIIObservationCalendar.cs`; `Operations/Readers/TypeIICalendarReader.cs:58-175`; `Operations/History/TypeIICalendarNativeHistory.cs:52-112`.
- Consequence: each operation replays the full calendar several times, and selecting an absent operation walks the entire terminal-history chain.
- Fix: carry out EX-06, or partition by calendar year with an explicit boundary rule.

**M13. TypeIIPeriod has three uncapped cycles, one of which records nothing.** NEW, high.
- Where: `Operations/Aggregates/TypeIIPeriod.cs:151-231, 383-401`; `Operations/Rules/TypeIIPeriodRules.cs:475-530`; `Operations/Handlers/GenerateDueControlOccurrencesHandler.cs:65-78`.
- Sequence: amend then cancel repeats without limit; each close validation appends; a new generation key with nothing newly due still appends an empty generation.
- Consequence: unbounded history, and each generation rereads every earlier manifest.
- Fix: refuse or confirm empty generations without a fact; cap amendments; move generation to its own owner.

**M14. Review and preparation loops have no cap.** KNOWN for occurrences (`docs/proposed/contexts/control-environment.md:297-298`, "no hard lifetime stream bound is claimed"); NEW for the other two. Medium: volume is probably low.
- Where: `Operations/Aggregates/ControlOccurrence.cs:198-206`; `Evaluations/Aggregates/ControlEvaluation.cs:176, 190, 293-303`; `Evidence/Aggregates/EvidenceRedaction.cs:69-75, 154-166`.
- Rule: aggregate-design, for repeatable cycles show what limits appends.
- Fix: set a round limit, or document expected volume per aggregate.

**M30. Every handling-policy event embeds the full history.** NEW. High on the shape, UNCERTAIN on the size failure.
- Where: `Retention/Aggregates/EvidenceHandlingPolicy.cs:65, 129`; `src/Badger.Common/Features/Retention/Events` (`EvidenceHandlingPolicyView State`).
- Rule: event-design, events are not mutable state snapshots; bound event size.
- Consequence: total stream size grows with the square of revisions. At 32 revisions with 2,000-character rationales one event exceeds the project's 48 KiB `DomainEventPayload.MaximumBytes`, which this aggregate does not check. The deployed stream frame limit would settle whether the append fails.
- Fix: raise only the changed facts and check the size.

#### Major: commands, processes and reactors

**M7. One capture saves the artifact twice.** NEW, high.
- Where: `Evidence/Models/EvidenceIntake.cs:85, 102`.
- Rule: aggregate-design, a handler saves its owning aggregate at most once; a save inside a helper counts.
- Sequence: registration is saved, inspection runs, and the verdict is saved. A concurrent capture of the same bytes throws an unhandled concurrency exception. A stop between saves leaves the artifact pending.
- Consequence: recovery depends on someone capturing the same bytes again. A duplicate capture with different metadata also returns success and drops that metadata.
- Fix: save registration only; inspect through a reactor and command.

**M15. An operating plan line can lock permanently.** NEW, high.
- Where: `Operations/Aggregates/ControlOperatingPlan.cs` (`PrepareProposal`; `_pending` is cleared only at 187 on approval); `Operations/Handlers/ApproveControlOperatingPlanHandler.cs:96-102`.
- Rule: validation-authority, a pending operation needs rejection, compensation or intervention.
- Sequence: propose a plan for control version 1, then approve control version 2. Approving the plan is refused because its version is no longer current. Proposing a replacement is refused because one is pending. No reject or withdraw exists.
- Consequence: the control can never get another approved operating plan.
- Fix: add reject/withdraw, or let a new proposal supersede a pending one.

**M16. A deferred occurrence review can never be completed.** NEW, high.
- Where: `Operations/Aggregates/ControlOccurrence.cs:220-222` refuses any review unless the latest fact is an attestation. `Operations/Rules/ControlOperationRules.cs:217` accepts `deferred`. `ListMyControlWorkHandler.cs:107-111` and `Work/Readers/FitzControlOccurrenceWorkItemDirectory.cs:178, 228` list it as review work.
- Tests pin both sides: `ControlOccurrenceAggregateTests.cs` treats `deferred` as terminal; `FitzControlOccurrenceWorkItemDirectoryTests.cs:250` keeps the work item.
- Consequence: a reviewer gets a work item that always fails with Conflict. `docs/proposed/contexts/control-environment.md:291-294` leaves the outcome vocabulary open but not this contradiction.
- Fix: allow review from `deferred` in the aggregate, or make it terminal everywhere.

**M17. Retiring a control does not cancel its future occurrences.** NEW, high.
- Where: `Operations/Reactors/ControlRetirementOccurrenceReactor.cs`. A search of `src`, `test`, `docs` and `tools` finds the type name only in its own file; `src/Badger.Host/BadgerServiceCollectionExtensions.cs` registers the other reactors but not this one.
- Rule: reactor-design, required work needs a running owner. Product rule CE-05 (`control-environment.md:222, 622`) requires the cancellation.
- Consequence: occurrences stay open after retirement. I found no reactor test.
- If it is registered as written, three problems follow: lines 37-47 replay every occurrence in the tenant and loop over children inside one reaction; an occurrence that was submitted at retirement and later returned is never cancelled; a permanent refusal stops the workload.
- Fix: register it after moving the fan-out to one process target per occurrence, as `ControlOccurrenceFanOut` does.

**M18. Disposition trusts a caller-supplied eligibility snapshot.** KNOWN (`docs/proposed/contexts/retention.md`, "Cross-owner hold and disposition authority"; `docs/proposed/reviews/retention-boundaries-review.md`). High. Would be a Blocker if wired.
- Where: `Retention/Aggregates/ArtifactDisposition.cs`. `Approve` and `RequestExecution` have no production caller; only `RecordArtifactDispositionResult` is wired.
- Fix: do not wire them until holds are ordered authoritatively against disposition.

**M28. Two reactors have no intervention outcome.** NEW, high.
- Where: `Evidence/Reactors/EvidenceArtifactInspectionEffectsReactor.cs:28-32` throws on every failure, including an invalid registration or a held purge; `Evaluations/Reactors/ControlEvaluationDeviationFindingReactor.cs:83-91` returns a permanent refusal as failure.
- Rule: reactor-design, a durable refusal records a rejection, compensation or intervention outcome.
- Consequence: one permanent failure suspends that tenant's workload, and later artifacts or evaluations wait behind it.
- Fix: retry only transient errors; record an intervention fact for permanent ones.

**M29. Member, person and waiver reads act as final authority.** KNOWN for responsibilities (`control-environment.md:175-182`). Code high; violation UNCERTAIN.
- Where: `Controls/Handlers/ApproveControlHandler.cs:69-88`; `Controls/Services/ControlOperations.Responsibilities.cs:60-100`; `Operations/Services/OperatingAuthority.cs:69-148`.
- Sequence: hydrate the member, then commit on the control. A suspension between the two is not seen.
- What would settle it: a product decision that eligibility at the time of decision is enough. If so, record the observed position in the fact.

**M31. A cancelled occurrence appears to block the Type II close.** UNCERTAIN, NEW, medium.
- Where: `Operations/Services/TypeIIPeriodCloseReconciliation.cs:204-205` counts every state except approved, action_requested and deferred as missing work, which includes `cancelled`.
- Sequence: a Compliance Lead cancels an expected occurrence. The close validation then reports missing work, and the expected population is frozen.
- What would settle it: whether an amendment can remove that expected occurrence. I did not trace that path.

#### Major: reads

**M8. Corrupt artifact history is reported as 404.** NEW, high.
- Where: `Evidence/Services/EvidenceArtifactMetadataRead.cs:68-78, 90, 141-148`.
- Rule: query-design, NotFound only when the source confirms absence.
- Consequence: an integrity failure looks like a missing artifact. Part of the detection matches exception message text.
- Fix: return Conflict or Unavailable and raise an operational signal.

**M19. A missing responsibility projection is reported as an empty set.** NEW, high.
- Where: `Responsibilities/Handlers/ListResponsibilitiesHandler.cs:34-39`; also `ListMemberResponsibilitiesHandler.cs:21-28` and `Responsibilities/Services/FitzMemberResponsibilityIndex.cs:34-42`.
- Sequence: assign, then list with `MinimumRevision = 1` before the projector runs. The view is null, so the handler returns success at revision 0 before reaching the minimum-revision check at line 44.
- Consequence: a caller who asked for freshness is told nobody is assigned. The conflict at 44-46 is also not marked transient.
- Fix: check the minimum before the null branch and return a retryable error.

**M20. The member responsibility row grows forever.** NEW. Growth high, failure point UNCERTAIN.
- Where: `Responsibilities/Services/FitzMemberResponsibilityIndex.cs:89-94, 110-122`.
- Consequence: one value holds every assignment a member ever had, including revoked ones, and is rewritten on each change. The query has no paging. The project's content store assumes a 65,535-byte frame (`Content/Persistence/FitzKvImmutableContentStore.cs:70-71`); if that applies here, the projector eventually stops.
- Fix: index the existing per-assignment rows by member and page them.

**M21. Retention reads scan the tenant repeatedly.** KNOWN in part (`docs/proposed/contexts/retention.md`). High.
- Where: `Retention/Readers/ArtifactRetentionReader.cs:58-61, 70-78`; `ArtifactRetentionRead.cs:34, 43`; `ListArtifactLegalHoldsHandler.cs:38, 64`; `Retention/Models/ArtifactRetentionLegacyGuard.cs:42`.
- Consequence: one query performs four full legal-hold scans and hydrates every hold. The legacy guard scans its whole area on every retention command and read.
- Fix: project holds by artifact; retire the guard after migration.

**M22. Evidence request lists replay and hydrate every request.** NEW, high. `Evidence/Readers/EvidenceRequestReader.cs:63-73`, `ListEvidenceRequestsHandler.cs:47-50`, `GetEvidenceRequestHandler.cs:26`. Rule: query-design, keep aggregate hydration in the write path. Fix: a request directory projection.

**M23. Evidence support status stops working at 20,000 records.** NEW, high. `Evidence/Services/EvidenceSupportStatusRead.cs:18, 62-81, 116-121`. It scans the tenant twice per page, hydrates every support, and past the cap returns a permanent Conflict for the whole tenant. Fix: a projection keyed by program and target.

**M24. Control operations queries rebuild the program from events.** NEW, high.
- Where: `Operations/Readers/ControlOperationsReader.cs:90-134`, used by `ListMyControlWorkHandler.cs:73`, `ListControlOperatingBlockersHandler.cs:74-96`, list/get occurrence and plan queries, `EvidenceSupportTargetSource.cs:92`, and the plan and occurrence commands.
- Consequence: two tenant-wide area scans plus hydration and content reads for every plan and occurrence. The blockers query also pages through all controls and loads each one again. Linking one occurrence as evidence loads the whole program. `ListMyControlWork` has no paging.
- Fix: plan and occurrence projections; use `ReadOccurrenceAsync` for the single-occurrence check.

**M25. Evaluation reads scan every evaluation in the tenant.** NEW, high. `Evaluations/Readers/ControlEvaluationReader.cs:92-100` (to find retests of one evaluation), `106-184` (to list one control). `RaiseEvaluationDeviationFindingHandler.cs:76` pays the same cost per finding. Fix: project retest links and evaluations by control.

**M26. Control queries replay each control on the page.** NEW, high. `Controls/Services/FitzControlDraftDirectoryV2.cs:117-130` hydrates and replays up to 200 controls per page; the single-control queries do the same for one (`Controls/Readers/ControlReader.cs:83-123`). Rule: query-design. Fix: store the response fields in the directory row with source evidence.

**M27. Source-proof reads start from the beginning of a cross-tenant selector.** KNOWN by code comment (only global selectors report global offsets). Cost UNCERTAIN.
- Where: `SourceFacts/Models/FitzSourceFactResolver.cs:58-82`; `SourceFacts/Readers/FitzAuthoritativeSnapshotReader.cs:58-74, 100-151`.
- Consequence: each proof build or check reads `stream://*/{area}/{resource}` from offset 0. Each snapshot capture replays `stream://**`, the entire broker, and then reads one record per batch. Records are filtered by tenant before decoding in the reader, so I found no cross-tenant exposure.
- What would settle it: whether Fitz seeks within a resource selector. The `stream://**` capture is unbounded either way.

#### Minor

- **m1. Retry comparison includes the display name.** NEW. `EvidenceHandlingPolicy.cs:225-228`, `ArtifactEngagementHold.cs`, `ArtifactDisclosure.cs:84-88`, `ArtifactDisposition.cs`, `ReleaseEvidenceArtifactQuarantineHandler.cs:73-74`. A renamed user's exact retry conflicts. `AcceptedOperationBinding` deliberately ignores display.
- **m2. The disposition-result handler refuses a retry for an earlier attempt** that the aggregate would confirm (172-179). NEW. `Retention/Handlers/RecordArtifactDispositionResultHandler.cs:80-84`.
- **m3. Events carry state snapshots and envelope data.** NEW. Retention events embed whole `*View State` objects. Control, period and calendar facts embed headers. Most events repeat tenant, subject ID, revision, actor and time already in metadata. Rule: event-design.
- **m4. `ResponsibilityAssigned` and `ResponsibilityRevoked` are one contract for three owners**, with Control, Commitment and Boundary header fields on each. KNOWN in part (CE-02).
- **m5. Event contracts nothing raises.** NEW. `TypeIIOperatingPlanReviewed/Proposed/Approved`, `MissingOccurrenceRecorded`, `FutureControlScheduleRevised`, `GovernanceReviewScheduled`, `ObservationPeriodEnded`: no `new` expression in `src`. Confirm no stored history needs them before removal.
- **m6. Plan lines have no stated bound.** UNCERTAIN. `ControlEvaluationPlan`, `ControlOperatingPlan`. `docs/proposed/local-invariants.md` allows low-churn histories; record the expected volume.
- **m7. The control and period lists require the whole tenant area to be idle.** NEW. `Controls/Services/ControlDraftListReadConsistency.cs:27-55`, `Operations/Services/ObservationPeriodDirectoryReadConsistency.cs:28-48`. Any unprojected write anywhere in the tenant's area fails the page with a retryable conflict, so steady writes can starve readers.
- **m9. Storage holds are never placed.** NEW. `PlaceHoldAsync`/`RemoveHoldAsync` have no caller in `src`, so a legal or engagement hold never reaches the store and `DeleteAsync`'s held check protects nothing. Hold and delete in `Artifacts/Persistence/LocalArtifactContentStore.cs:146-191` are also check-then-act. Rises to Major when disposal is wired (M18).
- **m8. Missing regression tests** for the sequences in M1, M4, M5, M6, M15 and M17. Based on name searches plus the presence of the defects, not a full read of the tests.

### (c) Not read

- Controls: `ControlRules`, `ControlFactFactory`, `ControlFactContent`, `ControlContent`, `ControlResponses`, `ControlWaiverProof`, the history directory files, the applicability and scope validators, every impact contributor except applicability, and the Revise, Discard, ProposeSuccessor, ProposeRetirement and Withdraw handlers, plus the version, revision, decision and owner-person Get/List handlers not cited above.
- Evaluations: `ControlEvaluationHistory`, the replay-cut files, the Submit and Review handlers, most of the Start handler, and most of `ControlEvaluationRules`.
- Operations: the Propose/Approve Type II operating plan handlers, `OpenControlOccurrence` beyond its preparation, `CorrectControlAttestation`, `OccurrenceAttestation`, `OperatingPlanChecks`, `TypeIIPeriodCloseMaterialReader`, `TypeIIPeriodCloseSourcePublication`, `TypeIIPeriodContent`, `TypeIIPeriodFactContent`, `TypeIIRangeContent`, the range verifier, `ControlOperatingPlanLine`, and most of `TypeIIPeriodRules` and `FitzObservationPeriodDirectory`.
- Evidence: the body of `EvidenceRedactionHistory`, and most of `EvidenceRedactionSources`.
- Outside scope and not checked: the shared process runner (`ProcessRootReaction`), including what it does when a range or fan-out step fails permanently; `FitzKvProjectionStore` checkpoint atomicity; host authorizer wiring.
- The project docs were searched for these topics, not read end to end.


---

## Portia audit: Risks, Providers, Remediation, Changes, Incidents

Read-only audit. No build, test or git write was run; every finding comes from reading code.
Paths are relative to `src/Badger.Core/Features/` unless they start with `src/`, `docs/` or `.agents/`.
Counts: 1 Blocker, 16 Major, 12 Minor.

Runner semantics used below (Portia docs/operations.md): a non-transient failed `Result` stops a workload at once; a transient failure or an exception is retried to `FailureAttemptLimit` (default 10), then that tenant's workload is suspended. An event is never skipped.

### (a) Aggregates

| Aggregate (file) | Invariant | Stream ID | Bound | Verdict |
|---|---|---|---|---|
| Risks/Aggregates/RiskDraft.cs | One revision line per risk | `risks`/{riskId} | Own revisions; O(1) state; no retirement state | OK (no terminal state) |
| Risks/Aggregates/RiskEvaluation.cs | Current assessment/treatment/acceptance of a risk | `risk-evaluations`/{riskId} | None: three repeating lifecycles, never terminal; O(1) state | VIOLATION (M3, KNOWN) |
| Risks/Aggregates/RiskGovernance.cs | Current risk owner; plus one fact per trigger | `risk-governance`/IdentityOf(tenant,program,risk) | None: grows with method and boundary versions | VIOLATION (M2, KNOWN) |
| Risks/Aggregates/RiskMethod.cs | One publication line per program | `risk-methods`/V5(tenant, program) | Own low-churn versions; O(1) state | OK |
| Risks/Aggregates/RiskReassessmentTrigger.cs | Trigger triaged once | `risk-reassessment-triggers`/{triggerId} | 2 events; 200 affected risks | OK on bound; roster in the event (m3) |
| Risks/Aggregates/RiskTreatmentAction.cs | One action, one completion decision | `risk-treatment-actions`/IdentityOf(..action) | Terminal completed/cancelled; submit/reject and accept/cancel-review cycles have no cap | OK (own churn) |
| Risks/Aggregates/RiskTreatmentAssertion.cs | One current assertion per risk and control | `risk-control-treatments`/IdentityOf(tenant,program,risk,control) | Own churn; no terminal state; O(1) state | OK |
| Providers/Aggregates/Provider.cs | One pending change; one revision line | `providers`/{providerId} | 2-3 events per revision; no terminal state; O(1) state | OK |
| Providers/Services/ProviderNameClaim.cs | One holder per normalized name | `provider-name-claims`/IdentityOf(tenant,name) | One re-pin per provider change, even when the name is unchanged | UNCERTAIN (m10, KNOWN) |
| Providers/Aggregates/ProviderAssuranceReport.cs | One report revision line | `ReportIdentity(tenant,provider,report)` | None: 2 facts per independent provider review; never terminal | VIOLATION (M5) |
| Providers/Aggregates/ProviderAssuranceReview.cs | Requested, then recorded or canceled | `ReviewIdentity(tenant,review)` | 2 events | OK |
| Providers/Aggregates/ProviderAssuranceGap.cs | Gap closes once | `GapIdentity(tenant,provider,gap)` | Terminal on close; risk-acceptance admissions uncapped while open | UNCERTAIN (M6) |
| Providers/Aggregates/ProviderRiskAcceptance.cs | One link | `RiskAcceptanceIdentity(tenant,link)` | 1 event | OK |
| Remediation/Aggregates/FindingAggregate.cs | Close only with every action resolved | `findings`/V5(program, finding) | None: child roster, outcomes, proposals, reopen cycle; O(children+proposals) state | VIOLATION (M1, KNOWN) |
| Remediation/Aggregates/CorrectiveAction.cs | One action completes or cancels once | `corrective-actions`/IdentityOf(...) | Terminal, but closure-use pairs are appended afterwards | VIOLATION (M4) |
| Remediation/Aggregates/Waiver.cs | Requested, decided, revoked | `waivers`/{waiverId} | 3 events; scope list and text have no size limit | VIOLATION (M8) |
| Changes/Aggregates/SignificantChange.cs | One change line and its assessment | `significant-changes`/{changeId} | None: no reachable terminal status; content snapshot is cumulative | VIOLATION (M7) |
| Incidents/Aggregates/ComplianceIncident.cs | One incident to resolution | `compliance-incidents`/{incidentId} | Terminal on resolution; compact current-only content, but the token list `Assessments` keeps one small entry per assessed version | OK |

Retry evidence is sound in every aggregate read: `AcceptedOperationBinding` compares owner, actor identity (display excluded), intent digest and expected revision, and `NativeOperationExecutor` looks the identity up on the hydrated owner before advisory reads.

### (b) Findings

#### Blocker

**B1. Residual assessment treats unguarded reads of other owners as final authority.** KNOWN, docs/proposed/contexts/risk-and-provider-oversight.md (RiskAssessment). Confidence: high on behavior, medium on severity.
- Where: Risks/Services/RiskEvaluationOperations.cs:66-78 (assessment), :119-128 (acceptance).
- Rule: validation-authority, "advisory reads are not the final decision"; the code-review rubric's Blocker example is the same shape.
- Sequence: RecordRiskAssessment(residual) reads open triggers and `HasAcceptedControlTreatment` from RiskGovernance and RiskTreatmentAssertion. Before the RiskEvaluation append, another command retires the control treatment or a trigger is raised. Only the RiskEvaluation stream is concurrency-checked, so the append succeeds. AcceptRisk has the same gap for the current method's appetite threshold and the current risk owner (separation of duties).
- Consequence: a residual score, and then an acceptance, commits with no accepted control behind it. The project doc says no residual assessment may claim these guards until a protocol exists.
- Fix: admit the relied-on treatment and requirement through their owners (pending state plus source use), or record the exact versions cited and stop presenting the guard as enforced. The doc says the second option is not approved, so it needs a decision.

#### Major

**M1. Finding is a roster of its actions and their outcomes.** KNOWN, docs/proposed/contexts/assurance-work.md AW-02, AW-09. High.
- Where: Remediation/Aggregates/FindingAggregate.cs:83, :89-90 (dictionaries), :460-495 (admit and outcome), :587-598 (apply).
- Rule: aggregate-design, bounded stream and no child ledger on the parent.
- Sequence: each action adds an admission and an outcome fact; each proposal, return, withdrawal and reopen adds more, with no cap. Replayed state holds every action and every proposal author.
- Consequence: load time and conflicts grow for the life of the finding. Several commands also freeze the entire composed FindingView, including history, as their stored response (for example WithdrawFindingClosureHandler.cs:43-46), so stored content grows quadratically.
- Fix: keep action state on CorrectiveAction; settle closure through the AW-02/AW-09 replacement once approved; return a small registration instead of the full view.

**M2. RiskGovernance stores a trigger inbox beside owner assignment.** KNOWN, risk-and-provider-oversight.md:88 ("a risk does not record an event for every trigger"). High.
- Where: Risks/Aggregates/RiskGovernance.cs:137, :155; Risks/Readers/RiskGovernanceReader.cs:94-108.
- Rule: aggregate-design, one lifecycle per stream.
- Sequence: every method version and every non-first boundary approval appends a fact to every assessed risk. The duplicate check then reads the whole stream and one content blob per trigger on each raise.
- Fix: one RiskReassessmentRequirement stream per risk and reason; keep only owner assignment here.

**M3. RiskEvaluation holds assessments, treatment choices and acceptances forever.** KNOWN, same doc, Superseded owners. High.
- Where: Risks/Aggregates/RiskEvaluation.cs; full replay at Risks/Readers/RiskEvaluationReader.cs:95-158 on each command and query.
- Rule: aggregate-design, independent lifecycles and bounded streams.
- Fix: RiskAssessment and RiskAcceptance streams by ID.

**M4. CorrectiveAction appends after its terminal state.** NEW (the surrounding closure process is listed as superseded). High.
- Where: Remediation/Aggregates/CorrectiveAction.cs:274, :289.
- Rule: aggregate-design, a completed stream stops growing.
- Sequence: completed action, then closure authorized and canceled, then the finding is proposed again or reopened and closed again; each attempt adds an authorize/settle pair to every action.
- Consequence: terminal streams grow with another owner's retries.
- Fix: completion is immutable, so closure can cite the terminal fact without a use reservation.

**M5. ProviderAssuranceReport records every review that uses it.** NEW. High.
- Where: Providers/Aggregates/ProviderAssuranceReport.cs:200, :214.
- Rule: aggregate-design, foreign lifecycle in the owner's stream.
- Sequence: each ProviderAssuranceReview of the report adds two facts; reports have no terminal state. `SourceUseAggregateReader` then reads the stream a second time on every hydration.
- Fix: have the review cite the exact report revision, or cap and retire reports.

**M6. ProviderAssuranceGap has an uncapped list of admitted risk acceptances.** NEW; bound UNCERTAIN. Medium.
- Where: Providers/Aggregates/ProviderAssuranceGap.cs:277; Providers/History/ProviderGapHistory.cs:59, :120; Providers/Readers/FitzAssuranceDirectory.cs:231-232.
- Rule: aggregate-design, bounded stream; the aggregate should hold what its decision needs.
- Sequence: each new risk/acceptance pair adds a fact while the gap is open. Pair uniqueness is not in replayed state; it is set from a second raw read of the stream. The projected gap row carries the full list too.
- Settle by: a stated maximum per gap. If there is none, derive the link ID from the pair and let the link's own stream enforce uniqueness.

**M7. SignificantChange never ends and rewrites its full history on every change.** NEW for content growth; the owner is replaced in change-and-incident-oversight.md (CI-05). High.
- Where: Changes/Persistence/SignificantChangeContentStore.cs:42-53; Changes/Rules/SignificantChangeRules.cs:153, :188 ("closed" is checked but never set), :168, :217, :260, :308 (lists only grow).
- Rule: aggregate-design, terminal state and bounded size; event-design, no growing snapshots.
- Sequence: revise and assess repeatedly. Each mutation stores the cumulative view twice. The content store refuses objects over 16 MiB.
- Consequence: quadratic storage, slower commands, and eventually every further command on that change fails for good.
- Fix: store current-only content plus a history digest, as ComplianceIncident already does, and add a closing transition.

**M8. Waiver events have no size limit.** NEW. High.
- Where: Remediation/Aggregates/Waiver.cs:143-155, :197; Remediation/Handlers/RequestWaiverHandler.cs:12-28.
- Rule: event-design and aggregate-design, no unbounded list or text in an event.
- Sequence: RequestWaiver with thousands of scope records or a very long rationale passes every check I found (aggregate, handler, command record) and goes straight into the event. I found no waiver validator and no lower request-size limit in `src`; only the web server's default body limit applies.
- Fix: cap scope count and text length in `ValidateRequest`, the review comments and the revocation reason.

**M9. The incident list reads a checkpoint nobody writes.** NEW. High (not run).
- Where: src/Badger.Host/BadgerServiceCollectionExtensions.cs:2015 registers `ForTenant()`; Incidents/Readers/FitzComplianceIncidentDirectory.cs:70-72 loads the checkpoint for (tenant, `compliance-incidents`); Incidents/Services/ComplianceIncidentDirectoryReadConsistency.cs:29-49.
- Rule: query-design and projector-design, freshness evidence must come from the projection's own checkpoint. Portia's checkpoint key includes the pattern (`FitzKvCheckpoints.Key`).
- Sequence: the worker commits under the tenant-wide pattern. The query loads the area pattern, gets `Start`, finds the first incident event and answers "has not reached its source".
- Consequence: for any tenant with at least one incident, `ListComplianceIncidents` returns a transient conflict on every call. Tests miss it because they commit the checkpoint with the area pattern (ComplianceIncidentHttpTests.cs:282).
- Fix: register the projector with `ForTenant(ComplianceIncident.Area)`, like SignificantChange on line 2014, and plan the checkpoint rebuild. Add a test that uses the host registration.

**M10. SystemDescriptionDecisionReactor builds command terms from mutable state.** NEW. High.
- Where: Changes/Reactors/SystemDescriptionDecisionReactor.cs:86-103, :139-176.
- Rule: reactor-design, rebuild each dispatched command from the trigger or a recorded outcome.
- Sequence A: the command commits, the reply is lost, the change is revised and reassessed, and the event is replayed. The same command ID now carries another ContentVersion and assessment hash, so the owner reports a conflict.
- Sequence B (no-change path): the change is reassessed before the event is processed. `Find` returns null and :151 or :169 throws. The approved path skips this case at :99; the no-change path does not.
- Consequence: retries run out and the tenant's system-description workload is suspended.
- Fix: take the assessment version and hash from the decision fact, and treat a replaced assessment as a typed superseded outcome on both paths.

**M11. A valid refusal stops the same reactor.** NEW. Medium-high.
- Where: Changes/Rules/SignificantChangeRules.cs:294-295; Incidents/Rules/ComplianceIncidentRules.cs:269.
- Rule: reactor-design, record a participant's durable refusal, then report success.
- Sequence: the member who assessed the change also decides the system description. I found no check for this in Features/SystemDescription. The owner answers ActorProhibited on every attempt.
- Consequence: the workload is suspended and the change stays in `needs_review` with no recorded reason.
- Fix: refuse the decision at its entry point, and record a refused outcome the lead can act on.

**M12. One bad work ID blocks impact links for the whole tenant.** KNOWN shape (the command is listed as removed in change-and-incident-oversight.md); the blocking effect is NEW. High.
- Where: Changes/Reactors/LinkImpactReviewWorkReactor.cs:43-53; Changes/Handlers/LinkImpactReviewWorkHandler.cs:57; Changes/Readers/AccountableWorkItemOwnershipReader.cs:42-82.
- Rule: reactor-design, refusals need a durable outcome and an intervention path.
- Sequence: AssessSignificantChange accepts a well-formed but nonexistent RelatedReviewWorkId. The link handler answers transient conflict each time; after 10 attempts the workload is suspended.
- Consequence: no later change in that tenant gets its links until someone revises the bad change and restarts the worker. Each attempt also loads every work candidate in the program.
- Fix: verify ownership when the assessment is accepted, or record an unresolved-link outcome.

**M13. Quarantined processes have no way out.** NEW. High.
- Where: Processes/Processes/ProcessDriver.cs:126, :146, :172, :196 (`AbortAsync` has no caller in `src`); Processes/Processes/ProcessRecord.cs:87 (quarantined counts as terminal, so the sweep skips it).
- Rule: reactor-design, flag unresolved work for intervention.
- Sequence: any non-transient receiver failure quarantines the record. The reactor reports success and the checkpoint advances. Nothing in `src` lists, alerts on, retries or aborts the record.
- Consequence by owner: Provider keeps its pending change and refuses new ones; an admitted corrective action never materializes, so its finding can never close; RiskTreatmentAction keeps its pending review. Finding closure alone can be withdrawn by its proposer.
- Fix: record an intervention item on the owning record, and add an authorized resume/abort command.

**M14. Permanent verification failures are retried forever.** NEW. High.
- Where: Remediation/Processes/FindingClosureProcess.cs:97-100, :123-124; Providers/Processes/ProviderReviewProcess.cs:88-91, :139-142; Providers/Processes/ProviderRiskAcceptanceLinkMaterializer.cs:51-54.
- Rule: reactor-design, separate a lost or lagging read from a permanent failure.
- Sequence: these catch the general integrity exception and rethrow it as `SourceFactVerificationException`, which ProcessDriver.cs:108-117 always reschedules. RiskActionCompletionReviewProcess.cs:108, :149-151 makes the distinction correctly.
- Consequence: corrupt content, or a held action that is not resolved, loops with only an attempt count and a note.
- Fix: catch only the unavailable exception; let the rest reach quarantine (with M13 fixed).

**M15. Finding and risk governance reads scan the whole tenant.** NEW. High.
- Where: Remediation/Readers/FindingReader.cs:202-241 (used by ListFindingsHandler.cs:32); Risks/Readers/RiskGovernanceReader.cs:140-192, :302-340 (used by GetRiskGovernance, GetRiskEvaluation, assessment, acceptance, and treatment review/retire).
- Rule: query-design, serve queries from a read model and bound the work.
- Sequence: ListFindings reads every finding event in the tenant, rebuilds every finding and action in the program, then cuts one page. Reading one risk scans three tenant-wide areas.
- Consequence: cost grows with all tenant history, for one record, on both queries and commands.
- Fix: findings and risk-governance projections; carry the control ID in treatment commands so the owner is addressed directly.

**M16. Change and incident lists replay each row and can scan without limit.** NEW. High.
- Where: Changes/Handlers/ListSignificantChangesHandler.cs:53-155; Incidents/Handlers/ListComplianceIncidentsHandler.cs:54-155; Changes/Readers/SignificantChangeReader.cs:69-116; Incidents/Readers/ComplianceIncidentReader.cs:120-171.
- Rule: query-design, as above.
- Sequence: rows are read one at a time, and each is fully replayed with its content. If the caller cannot see the remaining rows, `HasVisibleAfterAsync` keeps going to the end of the program.
- Consequence: slow lists; any write to that area during the read fails the change list with a transient conflict.
- Fix: project handling class and assessor IDs so visibility is decided from the row, and cap rows inspected per page.

#### Minor

- **m1. Events repeat envelope data.** NEW, high. Tenant, aggregate ID, owner stream, revision/native sequence, actor and time are in the payload and again in `OperationProvenance`. Examples: src/Badger.Common/Features/Remediation/Events/CorrectiveActionCompletedV2.cs:14-16, src/Badger.Common/Features/Changes/Events/SignificantChangeRecorded.cs:13. Rule: event-design, leave these in `DomainEventMetadata`. Applies across all five features; fix in new event versions.
- **m2. Change, incident and risk-evaluation events carry a full state header, a content snapshot and the stored first response.** NEW, high. Rule: event-design, record what changed. RiskEvaluation's header also stores derived counts.
- **m3. Lists embedded in events.** KNOWN. `RiskReassessmentTriggerTriaged.AffectedRiskIds` (the doc says a trigger never carries a roster) and `FindingAnalysisRevised.AffectedRecords`. Both are capped (200 and 50).
- **m4. No-change facts are committed.** NEW, medium. Changes/Rules/SignificantChangeRules.cs:236-242 reports no change, yet a LinkImpactReviewWork with a new command ID still appends a `ChangeCount` 0 fact. Rule: aggregate-design, no-ops do not append.
- **m5. RiskReassessmentTrigger is not wired and its automatic path cannot match.** NEW, high. I found no registration of Risks/Handlers/ProgramRiskTriggerHandler.cs in the hosts and no reactor that sends the command. Lines 109 and 111 require `HandlingClass == "significant"`, but allowed values are public, internal, confidential and restricted, so change and incident triggers would always be refused.
- **m6. FindingClosureWithdrawalReactor is not registered.** NEW, high. Only tests construct it. The running closure process also settles a withdrawal, so the gap matters when that process is quarantined (M13). Line 22 discards the source check's `Result`; the verifier on line 26 still checks the source.
- **m7. Superseded outcomes are recognized by error text.** NEW, high. Changes/Services/ImpactReactionOutcomes.cs:81-86. Rule: reactor-design, branch on a typed outcome. Both sides share one constant, so this works today, but the contract is the message text rather than a result type.
- **m8. Reassessment fan-out handles the whole program in one reaction.** NEW, high. Risks/Services/RiskReassessmentFanOut.cs:63-92. One risk with a non-transient failure stops the workload, and every retry starts again from the first risk. Command IDs are stable, so replay is safe.
- **m9. Command handlers dispatch other owners' commands.** NEW, high. Remediation/Processes/FindingClosureFences.cs:82, :124; Risks/Processes/RiskActionReviewFences.cs:86, :131, called from the authorize and complete handlers. One command can cause an abort save plus one settlement per child. IDs are stable and the process replays it, so I found no lost state. Rule: command-design, dispatch at the entry point; the process abort/settle stages already exist for this.
- **m10. ProviderNameClaim grows with every provider change.** KNOWN (the claim becomes a check on Provider, RP-09), medium. A re-pin is recorded even when the name is unchanged. Settle by confirming expected provider revision volume, or skip the claim when the name is the same.
- **m11. Evidence request lists on treatment actions have no count limit.** NEW, medium. Risks/Services/RiskCommands.cs:74-75, used by AddRiskTreatmentActionHandler.cs:112 and SubmitRiskTreatmentActionCompletionHandler.cs:108. Each ID is a hydration, and later a process target.
- **m12. Smaller items.** NEW. (i) Permission or personal-actor checks run in handlers instead of authorizers, for example Risks/Handlers/AcceptRiskHandler.cs:17-25, Providers/Handlers/RecordProviderReviewHandler.cs:75-77, Remediation/Handlers/ReviewFindingClosureHandler.cs:31-46 (request-authorization). (ii) Single-record gets for providers, risks, waivers, findings, changes and incidents hydrate the aggregate to prove existence or freshness (query-design); their 404s do have evidence. (iii) ListComplianceIncidentsHandler.cs:74-76 returns NotFound when a listed row's detail is missing; it should be a transient conflict. (iv) FindingAggregate.cs:498 `AcceptClosure` always refuses and can be removed.

#### Checked and not reported

- Retry lookup order in `NativeOperationExecutor` and the receiver handlers.
- Unknown commit: no Badger code names `EventStreamCommitUnknownException`. It propagates and a retry with the same ID reconciles, which the rules allow.
- RecordActionOutcome against an open closure: unreachable, because a proposal requires zero unresolved actions.
- Projector writes for changes, incidents and provider assurance commit with their checkpoint.
- Checkpoint patterns for SignificantChange, RiskDraft, RiskDraftHistory, RiskEvaluation, Provider and ProviderAssurance match their readers.

### (c) Not read, or read only in part

- Not read: ReviseFindingHandler, SettleCorrectiveActionFindingClosureUseHandler, FindingHistory, FindingViews, FindingActors, FindingClosureEffects, IndependentChildMaterialization; GetRiskMethodVersionHandler, RiskTreatmentActionHistory, RiskTreatmentAssertionHistory, RiskDraftReader, RiskEvaluationContent, RiskDraftHistoryReadConsistency and the risk projectors/projection stores; RecordAssuranceReportHandler, ReviseAssuranceReportHandler, AbortProviderReviewHandler, AssuranceReferences, AssuranceDisclosure, ProviderSource, ProviderReviewVerifier, ProviderGapReplayCut/Digest; RiskActionReceiverAuthorizer, RiskReassessmentReactionAuthorizer.
- Partly read: AbortFindingClosureHandler, CancelCorrectiveActionHandler, AddRiskTreatmentActionHandler and ReviseRiskTreatmentActionHandler (opening parts or single lines), FindingClosureVerifier, FindingClosureProposalSources (not reached in the output), ProviderChangeImpactService after line 500 (searched only; its scans stop at 1000 records, except a full read of a provider's reports and reviews), FitzProviderDirectory, ComplianceIncidentRules after line 477, RestrictedComplianceRecordMutationAuthorizer, the GetSignificantChange authorizers, and most request/model records in Badger.Common.
- NamedRecords process and receiver code was read only through the Provider handlers and the NameClaim/NamedRecord base classes.
- Checkpoint pattern mismatches like M9 were checked only for these five features.
