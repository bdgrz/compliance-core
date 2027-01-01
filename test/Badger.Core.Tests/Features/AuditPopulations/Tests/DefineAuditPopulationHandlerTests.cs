using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Tests.Testing;
using AuditPopulationAggregate = Badger.Features.AuditPopulations.Aggregates.AuditPopulation;
using TypeIIPlanAggregate = Badger.Features.Examinations.Aggregates.TypeIIPlan;
using TypeIIPeriodAggregate = Badger.Features.Operations.Rules.TypeIIPeriodRules;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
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
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Responsibilities.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SourceUse.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AuditPopulations.Aggregates;
using Badger.Features.AuditPopulations.Commands;
using Badger.Features.AuditPopulations.Handlers;
using Badger.Features.AuditPopulations.Readers;
using Badger.Features.Controls.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Commands;
using Badger.Features.Operations.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.Features.AuditPopulations.Tests;

public sealed partial class DefineAuditPopulationHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 17, 18, 0, 0, TimeSpan.Zero);
    static readonly DateOnly PeriodStart = new(2026, 10, 1);
    static readonly DateOnly PeriodEnd = new(2027, 9, 30);

    [Fact]
    public async Task ShouldDefinePopulationFromExactFrozenCloseGivenCompleteDefinitionAndPersonalActor()
    {
        // Arrange
        await using var fixture = new Fixture();
        var closeSnapshotId = await fixture.SeedClosedPeriodAsync();
        var definition = fixture.Definition();
        var request = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId,
            fixture.PopulationId, fixture.PeriodId, closeSnapshotId, definition);

        // Act
        var result = await fixture.Handler().HandleAsync(fixture.Context(request),
            CancellationToken.None);
        var saved = (await fixture.Populations.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, TestContext.Current.CancellationToken)).Rules;

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("defined", saved.Current!.Status);
        Assert.Equal(fixture.PeriodId, saved.Current.TypeIIPeriodId);
        Assert.Equal(fixture.ExaminationId, saved.Current.ExaminationId);
        Assert.Equal(closeSnapshotId, saved.Current.CloseSnapshot.CloseSnapshotId);
        Assert.Equal(definition.Name, saved.Current.CurrentDefinition!.Content.Name);
        Assert.Equal(definition.Purpose, saved.Current.CurrentDefinition.Content.Purpose);
        Assert.Equal(definition.SourceUniverse, saved.Current.CurrentDefinition.Content.SourceUniverse);
        Assert.Equal(definition.InclusionRules, saved.Current.CurrentDefinition.Content.InclusionRules);
        Assert.Equal(definition.ExclusionRules, saved.Current.CurrentDefinition.Content.ExclusionRules);
        Assert.Equal(definition.ExpectedCompletenessEvidence,
            saved.Current.CurrentDefinition.Content.ExpectedCompletenessEvidence);
        Assert.Equal(definition.AuthorizedFields.Order(StringComparer.Ordinal),
            saved.Current.CurrentDefinition.Content.AuthorizedFields);
        Assert.Equal(definition.ControlIds, saved.Current.CurrentDefinition.Content.ControlIds);
        Assert.Equal(RbacIds.Member(fixture.TenantId, fixture.UserId),
            saved.Current.CurrentDefinition.RecordedByMemberId);
    }

    [Fact]
    public async Task ShouldRejectNonCurrentCloseSnapshotGivenPopulationDefinition()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedClosedPeriodAsync();
        var request = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId,
            fixture.PopulationId, fixture.PeriodId, Uuid.CreateVersion4(), fixture.Definition());

        // Act
        var result = await fixture.Handler().HandleAsync(fixture.Context(request),
            CancellationToken.None);
        var saved = (await fixture.Populations.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, TestContext.Current.CancellationToken)).Rules;

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Null(saved.Current);
        Assert.Equal(0, saved.Revision);
    }

    [Fact]
    public async Task ShouldRequirePersonalHttpActorGivenPopulationDefinition()
    {
        // Arrange
        await using var fixture = new Fixture();
        var closeSnapshotId = await fixture.SeedClosedPeriodAsync();
        var request = new DefineAuditPopulation(fixture.TenantId, fixture.ProgramId,
            fixture.PopulationId, fixture.PeriodId, closeSnapshotId, fixture.Definition());

        // Act
        var result = await fixture.Handler().HandleAsync(fixture.Context(request, RequestActor.System),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
    }

    internal sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly FixedTimeProvider _clock = new(Now.AddMonths(12).AddHours(3));
        public TimeProvider Clock => _clock;
        public void AdvanceClock() => _clock.Now = _clock.Now.AddMinutes(1);
        readonly ClaimsPrincipal _actor;

        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid ProgramId { get; } = Uuid.CreateVersion4();
        public Uuid UserId { get; } = Uuid.CreateVersion4();
        public Uuid PopulationId { get; } = Uuid.CreateVersion4();
        public Uuid PeriodId { get; } = Uuid.CreateVersion4();
        public Uuid PlanId { get; } = Uuid.CreateVersion4();
        public Uuid ExaminationId { get; } = Uuid.CreateVersion4();
        public Uuid ControlId { get; } = Uuid.CreateVersion4();
        public Uuid ControlOwnerId { get; } = Uuid.CreateVersion4();
        public Uuid ValidatorId { get; } = Uuid.CreateVersion4();
        public Uuid ExecutiveId { get; } = Uuid.CreateVersion4();
        public Uuid ReviewerId { get; } = Uuid.CreateVersion4();
        public Uuid ProposerId { get; } = Uuid.CreateVersion4();
        public Uuid GapId { get; } = Uuid.CreateVersion4();
        public InMemoryEventStore PeriodEvents { get; } = new();
        public IImmutableContentStore PeriodContent { get; } = TypeIIPeriodSeeds.NewContentStore();
        public TypeIIPeriodReader Periods => new(Reader, PeriodEvents, PeriodContent);
        public IAggregateReader Reader { get; }
        public IAggregateWriter Writer { get; }
        public IAggregateExecutor Executor { get; }

        public Fixture()
        {
            _actor = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("iss", "bdgrz"), new Claim("sub", UserId.ToString()),
                    new Claim("email", "compliance-lead@example.test")], "BdgrzSession"));
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(PeriodEvents);
            services.AddSingleton<IDomainEventReader>(PeriodEvents);
            services.AddSingleton<IImmutableContentStore>(PeriodContent);
            services.AddSingleton<ISourceFactResolver>(provider => new EventStoreSourceFactResolver(provider.GetRequiredService<IDomainEventReader>()));
            services.AddPortia();
            services.AddVerifiedAuditPopulationReader();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
            });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
            Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        }

        public AuditPopulationReader Populations => new(Reader, PeriodEvents, PeriodContent, new EventStoreSourceFactResolver(PeriodEvents));
        public AuditPopulationMutations Mutations => new(new NativeOperationExecutor(Reader, Executor, PeriodContent), Reader,
            Executor, PeriodEvents, PeriodContent, new EventStoreSourceFactResolver(PeriodEvents), Periods,
            new AuditPopulationSources(PeriodEvents, new EventStoreSourceFactResolver(PeriodEvents), PeriodContent), Clock);
        public AuditPopulationMutations MutationsFor(IImmutableContentStore content)
        {
            var resolver = new EventStoreSourceFactResolver(PeriodEvents);
            var verified = new AuditPopulationAggregateReader(Reader, PeriodEvents, content, resolver);
            return new(new NativeOperationExecutor(verified, Executor, content), verified, Executor, PeriodEvents,
                content, resolver, new TypeIIPeriodReader(verified, PeriodEvents, content),
                new AuditPopulationSources(PeriodEvents, resolver, content), Clock);
        }
        public DefineAuditPopulationHandler Handler() => new(Mutations, Periods, _clock);

        public Cntryl.Portia.RequestContext<DefineAuditPopulation> Context(
            DefineAuditPopulation request, ClaimsPrincipal? actor = null) => new(request,
            new RequestDispatchContext(actor ?? _actor, new HttpInvocation("POST",
                "/audit-populations/define", "/audit-populations/define", "population-define-test")));

        public async Task<Uuid> SeedClosedPeriodAsync()
        {
            var plan = new TypeIIPlanAggregate(TenantId, ProgramId, PlanId);
            Assert.Null(plan.Propose(PlanContent(), ProposerId, "Compliance lead", Now.AddDays(-3)));
            Assert.Null(plan.Review(plan.Revision, 1, "approve", "Reviewed controls and opening gaps.",
                ReviewerId, "Independent reviewer", Now.AddDays(-2)));
            Assert.Null(plan.Approve(plan.Revision, 1, "Approved for observation.", ExecutiveId,
                "CISO", "Executive approver", Now.AddDays(-1)));
            await Writer.SaveAsync(plan, new RequestDispatchContext(RequestActor.System));

            var period = new TypeIIPeriodAggregate(TenantId, ProgramId, PeriodId);
            Assert.Null(period.Start(plan.Current!, Opening(), ProposerId, "Compliance lead", Now));
            var occurrences = period.Current!.ExpectedOccurrences.Select(item => item.OccurrenceId).ToArray();
            Assert.Null(period.RecordCloseValidation(period.Revision,
                new TypeIIPeriodCloseValidationContent(SourceReferences(), occurrences, occurrences,
                    [], [], []), ValidatorId, "Close validator", Now.AddMonths(12)));
            Assert.Null(period.ApproveClose(period.Revision, [], "Reviewed the reconciled close.",
                ExecutiveId, "CEO", "Chief Executive", Now.AddMonths(12).AddHours(1)));
            var closeSnapshotId = Uuid.CreateVersion4();
            Assert.Null(period.FreezeClose(period.Revision,
                new TypeIIPeriodCloseSnapshotContent(closeSnapshotId, SourceReferences(), occurrences, []),
                ExecutiveId, "CEO", Now.AddMonths(12).AddHours(2)));
            await TypeIIPeriodSeeds.WriteAsync(Writer, PeriodContent, period);
            return closeSnapshotId;
        }

        public AuditPopulationDefinitionContent Definition() => new("Production changes",
            "Changes affecting the in-scope service.", "Approved production change register",
            PeriodStart, PeriodEnd, "Include approved production changes.",
            "Exclude canceled and rejected changes.", "Reconcile every source row exactly once.",
            ["control_id", "change_reference"], [ControlId]);

        TypeIIPlanContent PlanContent() => new(ExaminationId, Uuid.CreateVersion4(), Hash('a'),
            Uuid.CreateVersion4(), PeriodStart, PeriodEnd, "Audit Firm", ["security", "availability"],
            Uuid.CreateVersion4(), Uuid.CreateVersion4(), SourceReferences(),
            [new TypeIIControlPlanEntry(ControlId, Uuid.CreateVersion4(), "Quarterly access review",
                ControlOwnerId, "quarterly", 4, PeriodStart, null,
                ExpectedEvidenceDescriptions: ["Dated review record"])],
            [new TypeIICarriedForwardGap("finding", GapId, Uuid.CreateVersion4(), 1, Hash('b'), "carry")],
            [new TypeIIPlanGapAcknowledgement(GapId, "Open gap", "acknowledged",
                "The owner and due date were confirmed.")], []);

        TypeIIPeriodOpeningContent Opening() => new(ExaminationId, Uuid.CreateVersion4(), Hash('c'),
            SourceReferences(), [GapId]);

        static IReadOnlyList<ExaminationContentReference> SourceReferences() =>
            [Reference("boundary"), Reference("inventory"), Reference("control"),
                Reference("policy"), Reference("provider"), Reference("finding")];

        static ExaminationContentReference Reference(string sourceType) => new(sourceType,
            Uuid.CreateVersion5(Uuid.Empty, "population-source-record:" + sourceType),
            Uuid.CreateVersion5(Uuid.Empty, "population-source-version:" + sourceType), 1, Hash('d'));

        static string Hash(char value) => new(value, 64);

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
