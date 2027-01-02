using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Extensions;
using Cntryl.Fitz.Testing;
using Cntryl.Portia.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Contracts;
using Badger.Features.Independence.Services;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.History;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Projections;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Work.Models;
using Badger.Features.Work.Services;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Boundaries.Models;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Commitments.Models;
using Badger.Features.Commitments.Readers;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Readers;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Handlers;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Evidence.Handlers;
using Badger.Features.Evidence.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Handlers;
using Badger.Features.Operations.Queries;
using Badger.Features.Operations.Readers;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Readers;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Readers;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Authorizers;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Handlers;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Queries;
using Badger.Features.Remediation.Readers;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.Risks.Readers;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Handlers;
using Badger.Features.Work.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Operations.Tests;

/// <summary>
///     One program with an approved control, two program managers (lead and approver), and
///     contributor members who hold only read access until a plan assigns them operating work.
/// </summary>
sealed class OperationsFixture
{
    public required ServiceProvider Provider { get; init; }
    public required ManagerPermissions Permissions { get; init; }
    public required ProgramBoundaries Boundaries { get; init; }
    public required ProgramPolicies Policies { get; init; }
    public required ProgramCommitments Commitments { get; init; }
    public required ProgramRisks Risks { get; init; }
    public IImmutableContentStore Content => Provider.GetRequiredService<IImmutableContentStore>();
    public Uuid TenantId { get; } = Uuid.CreateVersion4();
    public Uuid ProgramId { get; } = Uuid.CreateVersion4();
    public Uuid LeadUserId { get; } = Uuid.CreateVersion4();
    public Uuid ApproverUserId { get; } = Uuid.CreateVersion4();
    public Uuid OwnerUserId { get; } = Uuid.CreateVersion4();
    public Uuid BackupUserId { get; } = Uuid.CreateVersion4();
    public Uuid ReviewerUserId { get; } = Uuid.CreateVersion4();
    public Uuid OutsiderUserId { get; } = Uuid.CreateVersion4();
    public Uuid PersonId { get; } = Uuid.CreateVersion4();
    public Uuid TeamId { get; } = Uuid.CreateVersion4();
    public DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public DateOnly ControlEffectiveFrom => Today.AddDays(-60);
    public Uuid ControlId => ControlDraft.IdFor(TenantId, ProgramId, "AC-OPS");
    public Uuid ControlVersionId => ControlVersionIds.Initial(ControlId);
    public Uuid OwnerMemberId => Member(OwnerUserId);
    public Uuid BackupMemberId => Member(BackupUserId);
    public Uuid ReviewerMemberId => Member(ReviewerUserId);
    public Uuid LeadMemberId => Member(LeadUserId);
    public Uuid ApproverMemberId => Member(ApproverUserId);
    public OperatingHolder OwnerHolder => new("member", OwnerMemberId);
    public ControlCadence Monthly => new("recurring", "monthly", ControlEffectiveFrom, 5);

    public Uuid Member(Uuid userId) => RbacIds.Member(TenantId, userId);

    public static async Task<OperationsFixture> CreateAsync(Func<IProcessRecordStore, IProcessRecordStore>? processStore = null,
        Func<IImmutableContentStore, IImmutableContentStore>? configureContent = null)
    {
        var permissions = new ManagerPermissions();
        var boundaries = new ProgramBoundaries();
        var provider = ProgramManagementServices.Build(
            permissions,
            portia => portia.AddRequestHandler<ProposeControlOperatingPlanHandler>()
                .AddRequestHandler<PreviewControlOperatingPlanHandler>()
                .AddRequestHandler<ApproveControlOperatingPlanHandler>()
                .AddRequestHandler<GetControlOperatingPlanHandler>()
                .AddRequestHandler<ListControlOperatingBlockersHandler>()
                .AddRequestHandler<ListMyControlWorkHandler>()
                .AddRequestHandler<OpenControlOccurrenceHandler>()
                .AddRequestHandler<AttestControlOccurrenceHandler>()
                .AddRequestHandler<CorrectControlAttestationHandler>()
                .AddRequestHandler<ReviewControlOccurrenceHandler>()
                .AddRequestHandler<GetControlOccurrenceHandler>()
                .AddRequestHandler<ListControlOccurrencesHandler>()
                .AddRequestHandler<RaiseFindingHandler>()
                .AddRequestHandler<RaiseOccurrenceFindingHandler>()
                .AddRequestHandler<ReviseFindingHandler>()
                .AddRequestHandler<ReviseFindingAnalysisHandler>()
                .AddRequestHandler<ProposeFindingClosureHandler>()
                .AddRequestHandler<ReviewFindingClosureHandler>()
                .AddRequestHandler<WithdrawFindingClosureHandler>()
                .AddRequestHandler<AddCorrectiveActionHandler>()
                .AddRequestHandler<CompleteCorrectiveActionHandler>()
                .AddRequestHandler<CancelCorrectiveActionHandler>()
                .AddRequestHandler<ChangeCorrectiveActionHandler>()
                .AddRequestHandler<RecordCorrectiveActionOutcomeHandler>()
                .AddRequestHandler<LinkFindingAcceptanceHandler>()
                .AddRequestHandler<ReopenFindingHandler>()
                .AddRequestHandler<GetFindingHandler>()
                .AddRequestHandler<ListFindingsHandler>()
                .AddRequestHandler<MaterializeCorrectiveActionHandler>()
                .AddRequestHandler<AuthorizeCorrectiveActionFindingClosureUseHandler>()
                .AddRequestHandler<CompleteFindingClosureHandler>()
                .AddRequestHandler<SettleCorrectiveActionFindingClosureUseHandler>()
                .AddRequestHandler<AbortFindingClosureHandler>()
                .AddRequestAuthorizer<FindingReceiverAuthorizer>()
                .AddRequestHandler<Badger.Features.Evidence.Handlers.OpenEvidenceRequestHandler>()
                .AddRequestHandler<Badger.Features.Evidence.Handlers.FulfilEvidenceRequestHandler>()
                .AddRequestHandler<Badger.Features.Evidence.Handlers.CancelEvidenceRequestHandler>()
                .AddRequestHandler<Badger.Features.Evidence.Handlers.GetEvidenceRequestHandler>()
                .AddRequestHandler<Badger.Features.Evidence.Handlers.ListEvidenceRequestsHandler>()
                .AddRequestHandler<ListWorkHandler>()
                .AddRequestHandler<GetWorkItemHandler>()
                .AddRequestHandler<ClaimWorkItemHandler>()
                .AddRequestHandler<AssignWorkItemHandler>()
                .AddRequestHandler<DelegateWorkItemHandler>()
                .AddRequestHandler<EscalateWorkItemHandler>()
                .AddRequestHandler<ListWorkRemindersHandler>()
                .AddRequestHandler<GetWorkDigestHandler>()
                .AddRequestHandler<SetWorkDigestPreferenceHandler>()
                .AddRequestHandler<GetWorkDigestPreferenceHandler>()
                .AddRequestAuthorizer<TenantAccessAuthorizer>()
                .AddRequestHandler<DefineControlEvaluationPlanHandler>()
                .AddRequestHandler<GetControlEvaluationPlanVersionHandler>()
                .AddRequestHandler<ListControlEvaluationPlanVersionsHandler>()
                .AddRequestHandler<StartControlEvaluationHandler>()
                .AddRequestHandler<RecordControlEvaluationStepHandler>()
                .AddRequestHandler<DisposeControlEvaluationDeviationHandler>()
                .AddRequestHandler<SubmitControlEvaluationHandler>()
                .AddRequestHandler<ReviewControlEvaluationHandler>()
                .AddRequestHandler<CancelControlEvaluationHandler>()
                .AddRequestHandler<GetControlEvaluationHandler>()
                .AddRequestHandler<ListControlEvaluationsHandler>()
                .AddRequestHandler<RaiseEvaluationDeviationFindingHandler>()
                .AddRequestAuthorizer<OperationsReactionAuthorizer>(),
            services =>
            {
                services.AddSingleton<IAccessGrantRolePermissionAuthorizer>(permissions);
                services.AddSingleton<ITenantDirectoryReader, ListedTenants>();
                services.AddSingleton<IProgramDirectoryReader, UnusedPrograms>();
                services.AddScoped<OperatingAuthority>();
                services.AddScoped<ControlOperationsReader>();
                services.AddScoped<RiskGovernanceReader>();
                services.AddScoped<Badger.Features.Evidence.Readers.EvidenceRequestReader>();
                services.AddScoped<Badger.Features.Readiness.Readers.ReadinessReader>();
                services.AddScoped<FindingReader>();
                services.AddScoped<FindingClosureVerifier>();
                services.AddScoped<FindingClosureFences>();
                services.AddSingleton<ISourceFactResolver>(provider =>
                    new EventStoreSourceFactResolver(provider.GetRequiredService<IDomainEventReader>()));
                services.AddScoped<ISeparationOfDutiesWaiverProofResolver, SeparationOfDutiesWaiverProofResolver>();
                IProcessRecordStore records = new FitzKvProcessRecordStore(
                    new PersistenceKvClient(new InMemoryKvClient()));
                services.AddSingleton(processStore?.Invoke(records) ?? records);
                services.AddSingleton(FindingClosureProcess.Definition());
                services.AddSingleton(IndependentChildMaterializationProcess.Definition());
                services.AddSingleton<IChildMaterializationReceiver, Badger.Features.Remediation.Processes.IndependentChildMaterialization>();
                services.AddSingleton<ProcessCatalog>(provider =>
                    new ProcessCatalog(provider.GetServices<ProcessDefinition>()));
                services.AddScoped<ProcessDriver>();
                services.AddScoped<ProcessRootReaction>();
                if (configureContent is not null)
                    services.AddSingleton<IImmutableContentStore>(configureContent(new FitzKvImmutableContentStore(
                        new PersistenceKvClient(new InMemoryKvClient()))));
                services.AddScoped<WorkQueueReader>();
                services.AddScoped<WorkQueueReadConsistency>();
                services.AddSingleton<IDomainEventReader>(provider =>
                    (IDomainEventReader)provider.GetRequiredService<IEventStore>());
                services.AddSingleton(new ControlActivationReleaseGate(true));
                services.AddSingleton(new ControlLifecycleReleaseGate(true));
                services.AddSingleton<IControlDraftDirectoryReader, ProgramControls>();
                services.AddSingleton<IBoundaryDirectoryReader>(boundaries);
                services.AddSingleton<ProgramPolicies>();
                services.AddSingleton<IPolicyDirectoryReader>(provider =>
                    provider.GetRequiredService<ProgramPolicies>());
                services.AddSingleton<ProgramCommitments>();
                services.AddSingleton<ICommitmentDraftDirectoryReader>(provider =>
                    provider.GetRequiredService<ProgramCommitments>());
                services.AddSingleton<ProgramRisks>();
                services.AddSingleton<IRiskDraftDirectoryReader>(provider =>
                    provider.GetRequiredService<ProgramRisks>());
            });
        var fixture = new OperationsFixture
        {
            Provider = provider,
            Permissions = permissions,
            Boundaries = boundaries,
            Policies = provider.GetRequiredService<ProgramPolicies>(),
            Commitments = provider.GetRequiredService<ProgramCommitments>(),
            Risks = provider.GetRequiredService<ProgramRisks>(),
        };
        boundaries.Events = provider.GetRequiredService<IDomainEventReader>();
        permissions.Managers.Add(fixture.LeadMemberId);
        permissions.Managers.Add(fixture.ApproverMemberId);
        ((ProgramControls)provider.GetRequiredService<IControlDraftDirectoryReader>()).Add(
            fixture.TenantId, fixture.ProgramId, fixture.ControlId);
        foreach (var user in new[] { fixture.LeadUserId, fixture.ApproverUserId, fixture.OwnerUserId,
                     fixture.BackupUserId, fixture.ReviewerUserId, fixture.OutsiderUserId })
            await ProgramManagementServices.SeedAsync(provider,
                new Member(fixture.TenantId, user), member => member.Register());
        await ProgramManagementServices.SeedAsync(provider,
            new PersonRules(fixture.TenantId, fixture.PersonId), person => person.Record("Pat Offline",
                null, ActorReference.ForMember(fixture.LeadMemberId, "Lead"),
                DateTimeOffset.UtcNow));
        await ProgramManagementServices.SeedAsync(provider, new Team(fixture.TenantId,
            fixture.TeamId), team => team.Define("Infrastructure"));
        await fixture.SeedControlAsync();
        await fixture.CatchUpBoundaryDirectoryAsync();
        return fixture;
    }

    public async Task CatchUpBoundaryDirectoryAsync()
    {
        var events = Provider.GetRequiredService<IDomainEventReader>();
        var cursor = EventCursor.Start;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString()),
                           cursor, CancellationToken.None))
            cursor = record.NextCursor;
        Boundaries.Checkpoint = new ProjectionCheckpoint(cursor);
    }

    async Task SeedControlAsync()
    {
        var admin = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow.AddDays(-61);
        var reviewId = Uuid.CreateVersion4();
        await ProgramManagementServices.SeedAsync(Provider, new ControlRules(TenantId, ControlId),
            control =>
            {
                Assert.True(control.Create(ProgramId, Uuid.CreateVersion4(), "AC-OPS",
                    new ControlDraftContent("Access review", "Review access",
                        "Management reviews user access", "Monthly review.",
                        ["Signed review record", "Ticket for each removal"]),
                    admin, "Admin", now).IsSuccess);
                Assert.Null(control.AssignResponsibility(new ResponsibilityScope("control",
                        ControlId, ControlVersionId, 1), Uuid.CreateVersion4(), OwnerMemberId,
                    ResponsibilityType.ControlOwner, admin, "Admin", now, now.AddMinutes(-1), null,
                    []));
                Assert.Null(control.Review(ProgramId, 1, reviewId, "accept", "Ok",
                    Uuid.CreateVersion4(), "Reviewer", now));
                return Command(control.Approve(ProgramId, 1, Uuid.CreateVersion4(), reviewId,
                    ControlEffectiveFrom, "Ready", new HashSet<Uuid> { OwnerMemberId },
                    Uuid.CreateVersion4(), "Approver", now));
            });
    }

    public Uuid SuccessorControlVersionId => ControlVersionIds.Sequence(ControlId, 2);

    /// <summary>Approves a successor of the initial control version, so the initial version is no longer current.</summary>
    public Task SucceedControlAsync(DateOnly effectiveFrom)
    {
        var reviewId = Uuid.CreateVersion4();
        var admin = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        return ProgramManagementServices.SeedAsync(Provider, new ControlRules(TenantId, ControlId),
            control =>
            {
                Assert.Null(control.ProposeSuccessor(ProgramId, ControlVersionId,
                    control.CurrentContent! with { ImplementationNarrative = "Weekly review." }, admin, "Author", now));
                Assert.Null(control.AssignResponsibility(new ResponsibilityScope("control", ControlId,
                        SuccessorControlVersionId, control.Revision), Uuid.CreateVersion4(), OwnerMemberId,
                    ResponsibilityType.ControlOwner, admin, "Author", now, now.AddMinutes(-1), null, []));
                Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept", "Ok",
                    Uuid.CreateVersion4(), "Reviewer", now));
                return Command(control.Approve(ProgramId, control.Revision, Uuid.CreateVersion4(), reviewId,
                    effectiveFrom, "Ready", new HashSet<Uuid> { OwnerMemberId }, Uuid.CreateVersion4(), "Approver",
                    now, null, "digest"));
            });
    }

    public Task RetireControlAsync(DateOnly effectiveUntil)
    {
        var reviewId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        return ProgramManagementServices.SeedAsync(Provider, new ControlRules(TenantId, ControlId),
            control =>
            {
                Assert.Null(control.ProposeRetirement(ProgramId, ControlVersionId, effectiveUntil,
                    "Replaced.", Uuid.CreateVersion4(), "Author", now));
                Assert.Null(control.Review(ProgramId, control.Revision, reviewId, "accept", "Ok",
                    Uuid.CreateVersion4(), "Reviewer", now));
                return Command(control.Retire(ProgramId, control.Revision, Uuid.CreateVersion4(),
                    reviewId, "digest", "Retire it.", Uuid.CreateVersion4(), "Approver", now));
            });
    }

    public Task SuspendAsync(Uuid userId) => ProgramManagementServices.SeedAsync(Provider,
        new Member(TenantId, userId), member => member.Suspend(LeadMemberId, "Lead",
            DateTimeOffset.UtcNow, "Left the company."));

    public void IncludeControlInDirectory(Uuid controlId) =>
        ((ProgramControls)Provider.GetRequiredService<IControlDraftDirectoryReader>())
        .Add(TenantId, ProgramId, controlId);

    public async Task AddToTeamAsync(Uuid userId)
    {
        await using var scope = Provider.CreateAsyncScope();
        var member = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Member(TenantId, userId));
        await ProgramManagementServices.SeedAsync(Provider,
            new TeamMember(TenantId, TeamId, Member(userId)),
            assignment => assignment.Assign(member.MembershipEpisodeId));
    }

    public Task RemoveFromTeamAsync(Uuid userId) => ProgramManagementServices.SeedAsync(Provider,
        new TeamMember(TenantId, TeamId, Member(userId)), membership => membership.Remove());

    public async Task<Uuid> ApprovedWaiverAsync(SeparationOfDutiesWaiverScope scope,
        Uuid beneficiaryMemberId)
    {
        var waiverId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow.AddMinutes(-5);
        await ProgramManagementServices.SeedAsync(Provider, new SeparationOfDutiesWaiver(TenantId,
            waiverId), waiver =>
        {
            Assert.Null(waiver.Record(scope, beneficiaryMemberId, LeadMemberId, "Lead",
                "Small team.", now, now.AddDays(30)));
            return Command(waiver.Approve(ApproverMemberId, "Approver", now));
        });
        return waiverId;
    }

    public RequestScenario Scenario(Uuid userId) => RequestScenario.For(Provider)
        .GivenActor(ProgramManagementServices.Actor(userId));

    public async Task<TOut> AsAsync<TOut>(Uuid userId, IRequest<TOut> request)
    {
        if (request is SubmitControlEvaluation or ReviewControlEvaluation)
        {
            var evaluation = await PersonalControlEvaluationTransportTests.HttpAsync(Provider, userId, request);
            return evaluation.Value;
        }
        if (request is ApproveControlOperatingPlan)
        {
            var approval = await PersonalOperatingPlanApprovalTransportTests.HttpAsync(Provider, userId, request);
            return approval.Value;
        }
        if (request is AttestControlOccurrence or CorrectControlAttestation or ReviewControlOccurrence)
        {
            var personal = await PersonalOccurrenceProofTransportTests.HttpAsync(Provider, userId, request);
            return personal.Value;
        }
        var result = await Scenario(userId).When(request).ExpectSuccess();
        return result.Value;
    }

    public async Task<ControlEvaluationPlanVersionView> GetOrDefineEvaluationPlanAsync(
        IReadOnlyList<EvaluationProcedureStep>? steps = null,
        bool testerIndependenceRequired = false)
    {
        await using var scope = Provider.CreateAsyncScope();
        var versions = await ControlEvaluationPlanReader.ReadAsync(scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), Content, TenantId, ProgramId, ControlId);
        if (versions.Count > 0)
            return versions[^1];
        var defaultSteps = steps ??
        [
            new EvaluationProcedureStep("design", "inspection",
                [new EvaluationInspectedItem("policy", "policy/access-review", "v3")],
                "Policy requires a monthly signed review."),
            new EvaluationProcedureStep("implementation", "reperformance",
                [new EvaluationInspectedItem("artifact", "exports/q3.csv", "sha256:ab12")],
                "Every leaver was removed."),
            new EvaluationProcedureStep("evidence_sufficiency", "inspection",
                [new EvaluationInspectedItem("artifact", "exports/q3.csv", "sha256:ab12")],
                "Export is complete and dated."),
        ];
        return await DefineEvaluationPlanAsync(0, "Evaluate control design and implementation.",
            defaultSteps, testerIndependenceRequired);
    }

    public async Task<ControlEvaluationPlanVersionView> DefineEvaluationPlanAsync(long expectedVersion,
        string objective, IReadOnlyList<EvaluationProcedureStep> steps,
        bool testerIndependenceRequired = false, Uuid? userId = null) =>
        (await AsAsync(userId ?? LeadUserId, new DefineControlEvaluationPlan(TenantId, ProgramId,
            ControlId, ControlVersionId, expectedVersion, objective, steps,
            testerIndependenceRequired)).ConfigureAwait(false)).Value;

    public Task<ControlOperatingPlanView> ProposeAsync(long expectedRevision,
        OperatingHolder? owner = null, OperatingHolder? backup = null, Uuid? reviewer = null,
        ControlCadence? cadence = null, DateOnly? effectiveFrom = null, Uuid? waiverId = null) =>
        AsAsync(LeadUserId, Propose(expectedRevision, owner, backup, reviewer, cadence,
            effectiveFrom, waiverId));

    public ProposeControlOperatingPlan Propose(long expectedRevision, OperatingHolder? owner = null,
        OperatingHolder? backup = null, Uuid? reviewer = null, ControlCadence? cadence = null,
        DateOnly? effectiveFrom = null, Uuid? waiverId = null, Uuid? planVersionId = null) =>
        new(planVersionId ?? Uuid.CreateVersion4(), TenantId, ProgramId,
        ControlId, expectedRevision, ControlVersionId, owner ?? OwnerHolder, backup,
        reviewer ?? ReviewerMemberId, cadence ?? Monthly, effectiveFrom ?? ControlEffectiveFrom,
        "Owner runs the review monthly.", waiverId);

    public async Task<ControlOperatingPlanView> PlanAsync(OperatingHolder? owner = null,
        OperatingHolder? backup = null, ControlCadence? cadence = null,
        DateOnly? effectiveFrom = null)
    {
        var revision = (await GetPlansAsync()).Revision;
        var proposed = await ProposeAsync(revision, owner, backup, cadence: cadence,
            effectiveFrom: effectiveFrom);
        return await AsAsync(ApproverUserId, new ApproveControlOperatingPlan(Uuid.CreateVersion4(), TenantId,
            ProgramId, ControlId, proposed.Revision, proposed.PlanVersionId, "Independent approval."));
    }

    public Task<ControlOperatingPlanSetView> GetPlansAsync() => AsAsync(OutsiderUserId,
        new GetControlOperatingPlan(TenantId, ProgramId, ControlId));

    public async Task<IReadOnlyList<ControlOccurrenceView>> OccurrencesAsync(string? state = null) =>
        (await AsAsync(OutsiderUserId, new ListControlOccurrences(TenantId, ProgramId, ControlId,
            state, 200))).Items;

    public Task<ControlOccurrenceView> GetOccurrenceAsync(Uuid occurrenceId) =>
        AsAsync(OutsiderUserId, new GetControlOccurrence(TenantId, ProgramId, ControlId,
            occurrenceId));

    public async Task<IReadOnlyList<ControlOperatingBlockerView>> BlockersAsync() =>
        (await AsAsync(OutsiderUserId, new ListControlOperatingBlockers(TenantId, ProgramId,
            200))).Items;

    public static IReadOnlyList<EvidenceReference> FullSupport =>
    [
        new(0, "external", "https://tickets.example/REV-1", "Signed review"),
        new(1, "record", "TICKET-42"),
    ];

    public AttestControlOccurrence Attest(ControlOccurrenceView occurrence, string result = "complete",
        IReadOnlyList<EvidenceReference>? evidence = null, string? rationale = null,
        Uuid? personId = null) => new(Uuid.CreateVersion4(), TenantId, ProgramId, ControlId,
        occurrence.OccurrenceId,
        occurrence.Revision, result, DateTimeOffset.UtcNow.AddMinutes(-10), null, null,
        "Reviewed all accounts.", rationale, evidence ?? FullSupport, personId);

    public ReviewControlOccurrence Review(ControlOccurrenceView occurrence, string outcome,
        IReadOnlyList<string>? actions = null, Uuid? waiverId = null) => new(Uuid.CreateVersion4(),
        TenantId, ProgramId, ControlId, occurrence.OccurrenceId, occurrence.Revision,
        occurrence.Attestations[^1].AttestationId, outcome, "Checked independently.", actions,
        waiverId);

    public OpenControlOccurrence Open(string trigger, DateOnly occurredOn, ControlBusinessWindow? window = null,
        long expectedRevision = 0, Uuid? commandId = null) => new(TenantId, ProgramId, ControlId, trigger, occurredOn,
        expectedRevision, commandId ?? Uuid.CreateVersion4(),
        window ?? new ControlEventWindow("test", Uuid.CreateVersion4().ToString()));

    public RaiseFinding Raise(Uuid ownerMemberId, DateOnly? dueOn = null, Uuid? findingId = null) => new(
        findingId ?? Uuid.CreateVersion4(), TenantId, ProgramId, new FindingSource("manual", null, null, "Terminated users kept VPN access."),
        "Stale VPN access", "Two leavers retained VPN access.", "high", "VPN", ownerMemberId,
        dueOn ?? Today.AddDays(14), [new FindingLink("control", ControlId.ToString())]);

    public Task<FindingView> GetFindingAsync(Uuid findingId) => AsAsync(OutsiderUserId,
        new GetFinding(TenantId, ProgramId, findingId));

    /// <summary>Raises a finding and returns its view.</summary>
    public async Task<FindingView> RaiseFindingAsync(Uuid ownerMemberId, DateOnly? dueOn = null, Uuid? userId = null)
    {
        var registration = await AsAsync(userId ?? LeadUserId, Raise(ownerMemberId, dueOn));
        return await GetFindingAsync(registration.FindingId);
    }

    /// <summary>Admits a corrective action, materializes it through its process, and returns the finding view.</summary>
    public async Task<FindingView> AddActionAsync(FindingView finding, Uuid ownerMemberId, DateOnly dueOn,
        string description = "Remove the stale access.", Uuid? userId = null, bool materialize = true)
    {
        var ack = await AsAsync(userId ?? LeadUserId, new AddCorrectiveAction(Uuid.CreateVersion4(), TenantId, ProgramId,
            finding.FindingId, finding.Revision, description, ownerMemberId, dueOn));
        Assert.NotEqual(Uuid.Empty, ack.OperationId);
        if (materialize)
            await MaterializeAsync(finding.FindingId);
        return await GetFindingAsync(finding.FindingId);
    }

    /// <summary>Completes an action with one evidence reference and returns the finding view.</summary>
    public async Task<FindingView> CompleteActionAsync(Uuid userId, FindingView finding, Uuid actionId,
        string notes = "Access removed.")
    {
        await AsAsync(userId, new CompleteCorrectiveAction(Uuid.CreateVersion4(), TenantId,
            ProgramId, finding.FindingId, finding.CorrectiveActions.Single(item => item.ActionId == actionId).Revision,
            actionId, notes, [new EvidenceReference(0, "external", "ticket-1", "Removal ticket", "unresolved")]));
        return await ReportCorrectiveActionOutcomesAsync(finding.FindingId);
    }

    /// <summary>Delivers original committed action outcomes through the real business reactor.</summary>
    public async Task<FindingView> ReportCorrectiveActionOutcomesAsync(Uuid findingId)
    {
        await using var scope = Provider.CreateAsyncScope();
        var reactor = new Badger.Features.Remediation.Reactors.CorrectiveActionOutcomeReactor(
            scope.ServiceProvider.GetRequiredService<IRequestBus>(),
            scope.ServiceProvider.GetRequiredService<ISourceFactResolver>(), Content);
        await new ReactorScenario(new TenantId(TenantId.ToString())).RunAsync(reactor);
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(TenantId.ToString(),
                           CorrectiveAction.Area), EventCursor.Start, CancellationToken.None))
        {
            Result reported;
            switch (record.Event)
            {
                case Badger.Features.Remediation.Events.CorrectiveActionCompletedV2 fact
                    when fact.ProgramId == ProgramId && fact.FindingId == findingId:
                    reported = await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<Badger.Features.Remediation.Events.CorrectiveActionCompletedV2>(record), CancellationToken.None);
                    break;
                case Badger.Features.Remediation.Events.CorrectiveActionCancelled fact
                    when fact.ProgramId == ProgramId && fact.FindingId == findingId:
                    reported = await reactor.HandleAsync(AdministratorTransitionHost.ReactionOf<Badger.Features.Remediation.Events.CorrectiveActionCancelled>(record), CancellationToken.None);
                    break;
                default:
                    continue;
            }
            Assert.True(reported.IsSuccess, reported.Error?.Message);
        }
        return await GetFindingAsync(findingId);
    }

    public CompleteCorrectiveAction Complete(FindingView finding, Uuid actionId, string notes,
        IReadOnlyList<EvidenceReference> evidence) => new(Uuid.CreateVersion4(), TenantId, ProgramId, finding.FindingId,
        finding.CorrectiveActions.Single(item => item.ActionId == actionId).Revision, actionId, notes, evidence);

    /// <summary>Accepts a closure as a reviewer over personal HTTP, runs its process, and returns the finding view.</summary>
    public async Task<FindingView> CloseAsync(Uuid userId, FindingView finding, Uuid? waiverId = null)
    {
        var review = await AcceptClosureAsync(userId, finding, waiverId);
        await RunClosureAsync(finding.FindingId, review.CommandId);
        return await GetFindingAsync(finding.FindingId);
    }

    /// <summary>Proposes the closure when needed and accepts it as a reviewer, leaving its process to the caller.</summary>
    public async Task<ReviewFindingClosure> AcceptClosureAsync(Uuid userId, FindingView finding, Uuid? waiverId = null)
    {
        await ReportCorrectiveActionOutcomesAsync(finding.FindingId);
        finding = await GetFindingAsync(finding.FindingId);
        if (finding.ClosureProposal is null)
        {
            var proposer = userId == LeadUserId && finding.OwnerMemberId != LeadMemberId
                ? User(finding.OwnerMemberId)
                : LeadUserId;
            var proposed = await ProposeClosureAsync(proposer, finding);
            Assert.True(proposed.IsSuccess, proposed.Error?.Message);
            finding = proposed.Value;
        }

        var review = ReviewOf(finding, waiverId);
        var accepted = await ReviewClosureAsync(userId, review);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        return review;
    }

    /// <summary>Proposes closure of the finding as it stands.</summary>
    public async Task<Result<FindingView>> ProposeClosureAsync(Uuid userId, FindingView finding)
    {
        var artifact = await ProposeFindingClosureHandlerTests.ArtifactAsync(this, EvidenceInspectionOutcome.Clean);
        await using var scope = Provider.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<ProposeFindingClosureHandler>(scope.ServiceProvider);
        return await handler.HandleAsync(ProposeFindingClosureHandlerTests.Context(
            ProposeFindingClosureHandlerTests.Command(this, finding, artifact), userId), CancellationToken.None);
    }

    /// <summary>The approval of the finding's current closure proposal.</summary>
    public ReviewFindingClosure ReviewOf(FindingView finding, Uuid? waiverId = null) =>
        new(Uuid.CreateVersion4(), TenantId, ProgramId, finding.FindingId, finding.Revision,
            finding.ClosureProposal!.ClosureId, finding.ClosureProposal.ProposalRevision, true,
            SeparationOfDutiesWaiverId: waiverId);

    /// <summary>Submits a closure review over personal HTTP.</summary>
    public async Task<Result<OperationAcceptedResponse>> ReviewClosureAsync(Uuid userId, ReviewFindingClosure review)
    {
        await using var scope = Provider.CreateAsyncScope();
        var handler = ActivatorUtilities.CreateInstance<ReviewFindingClosureHandler>(scope.ServiceProvider);
        return await handler.HandleAsync(ProposeFindingClosureHandlerTests.Context(review, userId), CancellationToken.None);
    }

    Uuid User(Uuid memberId)
    {
        if (memberId == OwnerMemberId)
            return OwnerUserId;
        if (memberId == BackupMemberId)
            return BackupUserId;
        if (memberId == ReviewerMemberId)
            return ReviewerUserId;
        if (memberId == ApproverMemberId)
            return ApproverUserId;
        throw new InvalidOperationException("The fixture member has no known user.");
    }

    /// <summary>Starts and drives the materialization process of every admitted action of the finding.</summary>
    public Task MaterializeAsync(Uuid findingId) =>
        FindingProcesses.MaterializeAsync(Provider, TenantId, ProgramId, findingId);

    /// <summary>Starts (if absent) the closure process of an accepted closure.</summary>
    public Task<ProcessRecord> StartClosureAsync(Uuid findingId, Uuid commandId) =>
        FindingProcesses.StartClosureAsync(Provider, TenantId, ProgramId, findingId, commandId);

    /// <summary>The receiver command a step of the closure record builds, with the deterministic command id of the driver.</summary>
    public async Task<IRequest<ReceiverOutcome>> ClosureStepAsync(ProcessRecord record, string stage, string receiver,
        string? target)
    {
        await using var scope = Provider.CreateAsyncScope();
        var definition = scope.ServiceProvider.GetRequiredService<ProcessCatalog>().Get(FindingClosureEffects.ProcessName);
        return (await definition.CreateReceiver(new ProcessStep(record, stage, receiver, target,
            EffectIdentity.CommandId(record.Source.EventId, $"{FindingClosureEffects.ProcessName}:{receiver}",
                target ?? "-", record.Episode)), scope.ServiceProvider, CancellationToken.None))!;
    }

    /// <summary>Dispatches a receiver as the trusted process principal, in its own scope.</summary>
    public async Task<Result<ReceiverOutcome>> SendReceiverAsync(IRequest<ReceiverOutcome> command)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(command,
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
    }

    public async Task<CorrectiveAction> ActionAsync(Uuid findingId, Uuid actionId)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new CorrectiveAction(TenantId, ProgramId, findingId, actionId));
    }

    public async Task<FindingAggregate> FindingStreamAsync(Uuid findingId, Uuid selectedClosureRoot = default)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new FindingAggregate(TenantId, ProgramId, findingId, selectedClosureRoot: selectedClosureRoot));
    }

    public async Task<FindingHistorySnapshot> FindingHistoryAsync(Uuid findingId)
    {
        await using var scope = Provider.CreateAsyncScope();
        var finding = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new FindingAggregate(TenantId, ProgramId, findingId));
        return await FindingHistory.ReadAsync(scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), finding);
    }

    public Task<ProcessKey> ClosureKey(Uuid commandId) => FindingProcesses.ClosureKey(Provider, TenantId, commandId);

    /// <summary>Drives the closure process of an accepted closure until it is terminal or waits.</summary>
    public Task<ProcessRecord> RunClosureAsync(Uuid findingId, Uuid commandId) =>
        FindingProcesses.RunClosureAsync(Provider, TenantId, ProgramId, findingId, commandId);

    static Result Command(CommandFailure? failure) => failure is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, failure.Message!));

    /// <summary>Grants tenant access to everyone and program management to listed members only.</summary>
    public sealed class ManagerPermissions : IPermissionAuthorizer, IAccessGrantRolePermissionAuthorizer
    {
        public HashSet<Uuid> Managers { get; } = [];
        public HashSet<(Uuid MemberId, string Permission)> RiskApprovers { get; } = [];

        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(
            permission == IProgramReadRequest.ReadPermission || Managers.Contains(memberId) ||
            RiskApprovers.Contains((memberId, permission)));

        /// <summary>Managers hold the Compliance Lead role in this fixture; no other role is granted.</summary>
        public ValueTask<bool> IsAllowedAsRoleAsync(Uuid tenantId, Uuid userId, Uuid memberId, Uuid programId,
            Uuid roleId, string permission, CancellationToken ct = default) => ValueTask.FromResult(
            roleId == BuiltInRbac.ComplianceManagementRoleId(tenantId) && Managers.Contains(memberId));
    }

    /// <summary>Satisfies composition for work that addresses its program directly.</summary>
    sealed class UnusedPrograms : IProgramDirectoryReader
    {
        public ValueTask<ProgramView?> GetAsync(Uuid tenantId, Uuid programId, CancellationToken ct = default) =>
            throw new NotSupportedException();
        public ValueTask<Page<ProgramView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<Page<ProgramRevisionView>?> ListRevisionsAsync(Uuid tenantId, Uuid programId, int limit,
            string? cursor, CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<ProgramRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid programId, long revision,
            CancellationToken ct = default) => throw new NotSupportedException();
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    /// <summary>A tenant directory that knows every requested tenant and lists none.</summary>
    sealed class ListedTenants : ITenantDirectoryReader
    {
        public ValueTask<TenantView?> GetAsync(Uuid tenantId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantView?>(new TenantView(tenantId, "Acme", "acme"));

        public ValueTask<Page<TenantView>> ListAsync(int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<TenantView>([], null));
    }

    /// <summary>A program control directory that lists the seeded controls with no lag.</summary>
    sealed class ProgramControls : IControlDraftDirectoryReader
    {
        readonly List<(Uuid TenantId, Uuid ProgramId, Uuid ControlId)> _controls = [];

        public void Add(Uuid tenantId, Uuid programId, Uuid controlId) =>
            _controls.Add((tenantId, programId, controlId));

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<ControlDraftView?> GetAsync(Uuid tenantId, Uuid controlId,
            CancellationToken ct = default) => throw new NotSupportedException();

        public ValueTask<Page<ControlDraftView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<ControlDraftView>(_controls
                .Where(control => control.TenantId == tenantId && control.ProgramId == programId)
                .Select(control => new ControlDraftView(tenantId, programId, control.ControlId,
                    "AC-OPS", 1, "approved", "verified_member", "resolved",
                    new ControlDraftContent("t", "o", "d", "n", ["e"]), Uuid.Empty, "Admin",
                    DateTimeOffset.UtcNow))
                .ToImmutableArray(), null));

        public ValueTask<ControlDraftRevisionView?> GetRevisionAsync(Uuid tenantId,
            Uuid controlId, long revision, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    public sealed class ProgramBoundaries : IBoundaryDirectoryReader
    {
        readonly List<BoundaryView> _boundaries = [];

        public IDomainEventReader? Events { get; set; }
        public ProjectionCheckpoint Checkpoint { get; set; } = ProjectionCheckpoint.Start;
        public bool FollowSource { get; set; } = true;
        public Func<CancellationToken, ValueTask>? OnList { get; set; }

        public void Add(BoundaryView boundary)
        {
            var index = _boundaries.FindIndex(existing => existing.BoundaryId == boundary.BoundaryId);
            if (index < 0)
                _boundaries.Add(boundary);
            else
                _boundaries[index] = boundary;
        }

        public ValueTask<BoundaryView?> GetAsync(Uuid tenantId, Uuid boundaryId,
            CancellationToken ct = default) => ValueTask.FromResult(_boundaries.FirstOrDefault(
            boundary => boundary.TenantId == tenantId && boundary.BoundaryId == boundaryId));

        public async ValueTask<Page<BoundaryView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default)
        {
            if (OnList is not null)
                await OnList(ct);
            return new Page<BoundaryView>(_boundaries
                .Where(boundary => boundary.TenantId == tenantId && boundary.ProgramId == programId)
                .Take(limit).ToImmutableArray(), null);
        }

        public ValueTask<BoundaryVersionView?> GetVersionAsync(Uuid tenantId, Uuid boundaryId,
            Uuid versionId, CancellationToken ct = default) => ValueTask.FromResult<BoundaryVersionView?>(null);

        public ValueTask<Page<BoundaryVersionView>?> ListVersionsAsync(Uuid tenantId,
            Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult<Page<BoundaryVersionView>?>(new Page<BoundaryVersionView>([], null));

        public ValueTask<BoundaryVersionView?> GetEffectiveVersionAsync(Uuid tenantId,
            Uuid boundaryId, DateOnly effectiveOn, CancellationToken ct = default) =>
            ValueTask.FromResult<BoundaryVersionView?>(null);

        public ValueTask<BoundaryDecisionView?> GetDecisionAsync(Uuid tenantId, Uuid boundaryId,
            Uuid decisionId, CancellationToken ct = default) =>
            ValueTask.FromResult<BoundaryDecisionView?>(null);

        public ValueTask<Page<BoundaryDecisionView>?> ListDecisionsAsync(Uuid tenantId,
            Uuid boundaryId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult<Page<BoundaryDecisionView>?>(new Page<BoundaryDecisionView>([], null));

        public async ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default)
        {
            if (!FollowSource || Events is null)
                return Checkpoint;
            var cursor = EventCursor.Start;
            await foreach (var record in Events.ReadAsync(
                               EventStreamPattern.ForPattern(tenantId.ToString()), cursor, ct))
                cursor = record.NextCursor;
            return new ProjectionCheckpoint(cursor);
        }
    }

    public sealed class ProgramPolicies : IPolicyDirectoryReader
    {
        readonly List<PolicySummaryView> _policies = [];

        public Func<CancellationToken, ValueTask>? OnList { get; set; }

        public void Add(PolicySummaryView summary)
        {
            var index = _policies.FindIndex(existing => existing.PolicyId == summary.PolicyId);
            if (index < 0)
                _policies.Add(summary);
            else
                _policies[index] = summary;
        }

        public PolicySummaryView? Find(Uuid policyId) =>
            _policies.FirstOrDefault(policy => policy.PolicyId == policyId);

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);

        public async ValueTask<Page<PolicySummaryView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default)
        {
            if (OnList is not null)
                await OnList(ct);
            var offset = cursor is null ? 0 : int.Parse(cursor,
                System.Globalization.CultureInfo.InvariantCulture);
            var matching = _policies.Where(policy => policy.TenantId == tenantId &&
                    policy.ProgramId == programId)
                .OrderBy(static policy => policy.Identifier, StringComparer.Ordinal)
                .ToArray();
            var page = matching.Skip(offset).Take(limit).ToArray();
            var next = offset + page.Length;
            return new Page<PolicySummaryView>(page.ToImmutableArray(),
                next < matching.Length
                    ? next.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : null);
        }
    }

    public sealed class ProgramCommitments : ICommitmentDraftDirectoryReader
    {
        readonly List<CommitmentDraftView> _drafts = [];

        public ProjectionCheckpoint Checkpoint { get; set; } = ProjectionCheckpoint.Start;
        public ProjectionCheckpoint? CheckpointAfterNextList { get; set; }

        public void Add(CommitmentDraftView draft)
        {
            var index = _drafts.FindIndex(existing => existing.DraftId == draft.DraftId);
            if (index < 0)
                _drafts.Add(draft);
            else
                _drafts[index] = draft;
        }

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(Checkpoint);

        public ValueTask<CommitmentDraftView?> GetAsync(Uuid tenantId, Uuid draftId,
            CancellationToken ct = default) => ValueTask.FromResult(_drafts.FirstOrDefault(draft =>
            draft.TenantId == tenantId && draft.DraftId == draftId));

        public ValueTask<Page<CommitmentDraftView>> ListProgramAsync(Uuid tenantId,
            Uuid programId, int limit, string? cursor, CancellationToken ct = default)
        {
            var offset = cursor is null ? 0 : int.Parse(cursor,
                System.Globalization.CultureInfo.InvariantCulture);
            var matching = _drafts.Where(draft => draft.TenantId == tenantId &&
                    draft.ProgramId == programId)
                .OrderBy(static draft => draft.Identifier, StringComparer.Ordinal)
                .ToArray();
            var page = matching.Skip(offset).Take(limit).ToArray();
            var next = offset + page.Length;
            if (CheckpointAfterNextList is { } checkpoint)
            {
                Checkpoint = checkpoint;
                CheckpointAfterNextList = null;
            }
            return ValueTask.FromResult(new Page<CommitmentDraftView>(page.ToImmutableArray(),
                next < matching.Length
                    ? next.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : null));
        }

        public ValueTask<CommitmentDraftRevisionView?> GetRevisionAsync(Uuid tenantId,
            Uuid draftId, long revision, CancellationToken ct = default) =>
            ValueTask.FromResult<CommitmentDraftRevisionView?>(null);

        public ValueTask<CommitmentVersionView?> GetVersionAsync(Uuid tenantId, Uuid draftId,
            long version, CancellationToken ct = default) =>
            ValueTask.FromResult<CommitmentVersionView?>(null);

        public ValueTask<Page<CommitmentVersionView>> ListVersionsAsync(Uuid tenantId,
            Uuid draftId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<CommitmentVersionView>([], null));

        public ValueTask<Page<CommitmentDecisionView>> ListDecisionsAsync(Uuid tenantId,
            Uuid draftId, int limit, string? cursor, CancellationToken ct = default) =>
            ValueTask.FromResult(new Page<CommitmentDecisionView>([], null));

        public ValueTask<CommitmentDecisionView?> GetDecisionAsync(Uuid tenantId,
            Uuid draftId, Uuid decisionId, CancellationToken ct = default) =>
            ValueTask.FromResult<CommitmentDecisionView?>(null);
    }

    public sealed class ProgramRisks : IRiskDraftDirectoryReader
    {
        readonly List<RiskDraftView> _risks = [];

        public void Add(RiskDraftView risk)
        {
            var index = _risks.FindIndex(existing => existing.RiskId == risk.RiskId);
            if (index < 0)
                _risks.Add(risk);
            else
                _risks[index] = risk;
        }

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) => ValueTask.FromResult(ProjectionCheckpoint.Start);

        public ValueTask<RiskDraftView?> GetAsync(Uuid tenantId, Uuid riskId,
            CancellationToken ct = default) => ValueTask.FromResult(_risks.FirstOrDefault(risk =>
            risk.TenantId == tenantId && risk.RiskId == riskId));

        public ValueTask<Page<RiskDraftView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default)
        {
            var matching = _risks.Where(risk => risk.TenantId == tenantId && risk.ProgramId == programId)
                .OrderBy(static risk => risk.Identifier, StringComparer.Ordinal).ToArray();
            return ValueTask.FromResult(new Page<RiskDraftView>(matching.Take(limit).ToImmutableArray(), null));
        }

        public ValueTask<RiskDraftRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid riskId,
            long revision, CancellationToken ct = default) => ValueTask.FromResult<RiskDraftRevisionView?>(null);
    }
}
