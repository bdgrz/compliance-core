using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Projectors;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Testing;

/// <summary>
///     Registered firm staff assigned to engagements that were accepted straight on their owners, exactly as the
///     acceptance process leaves them, with the permanent practice walls committed. It drives the actual staff locator
///     projection and the directory reconciliation reactors over the production composition.
/// </summary>
sealed class AcceptedStaffFixture : IAsyncDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 10, 8, 12, 0, 0, TimeSpan.Zero);

    readonly IndependenceHost _host;

    AcceptedStaffFixture(DateTimeOffset? clock)
    {
        _host = new IndependenceHost(clock: clock is { } at ? new FixtureTimeProvider(at) : null);
    }

    public Uuid Tenant => _host.Tenant;

    public IServiceProvider Provider => _host.Provider;

    public IServiceProvider Services => _host.Scope.ServiceProvider;

    public IReadOnlyList<FirmStaffMemberView> Staff { get; private set; } = [];

    public FirmStaffMemberView Lead => Staff[0];

    public CheckpointIdentity Identity => IdentityOf(Tenant);

    public static CheckpointIdentity IdentityOf(Uuid tenant) => new("ActualStaffEngagementLocatorV1",
        EventStreamPattern.ForPattern(tenant.ToString(), ServiceEngagementIndependence.Area));

    /// <summary>Registers <paramref name="staffCount" /> attest staff and accepts <paramref name="engagementCount" /> engagements assigning all of them.</summary>
    public static async Task<AcceptedStaffFixture> CreateAsync(int staffCount = 1, int engagementCount = 1,
        DateTimeOffset? clock = null)
    {
        var fixture = new AcceptedStaffFixture(clock);
        var staff = new List<FirmStaffMemberView>();
        for (var index = 0; index < staffCount; index++)
            staff.Add(await fixture._host.RegisterStaffAsync("attest"));
        fixture.Staff = staff;
        for (var index = 0; index < engagementCount; index++)
            await fixture.AcceptAsync(fixture.Tenant, staff);
        return fixture;
    }

    /// <summary>Accepts one engagement of <paramref name="tenant" /> that assigns every staff member given.</summary>
    public async Task<(Uuid Engagement, Uuid Operation, ServiceEngagementAcceptanceView View)> AcceptAsync(Uuid tenant,
        IReadOnlyList<FirmStaffMemberView> staff, DateTimeOffset? at = null)
    {
        var when = at ?? Now;
        var partnerUser = Uuid.CreateVersion4();
        var partner = ActorReference.ForFirmStaff(partnerUser, "Synthetic partner");
        var client = ActorReference.ForMember(RbacIds.Member(tenant, Uuid.CreateVersion4()),
            "Synthetic client administrator");
        var rules = new IndependenceRuleVersionView(1, new IndependenceRuleContent(12,
            [new IndependenceServiceRuleContent("readiness", "conditionally_compatible", "impairing")],
            "Synthetic ratified test rules ONLY"), staff[0].Actor, when, true);
        var engagement = Uuid.CreateVersion4();
        await ServiceEngagementFacts.CreateAsync(Provider, tenant, engagement, new ServiceEngagementDraftContent(
            "attest", "Synthetic scope", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), staff[0].StaffMemberId),
            staff[0], client, when);
        var view = new ServiceEngagementAcceptanceView(tenant, engagement, 1, 1, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), partnerUser, 1, 1, "Synthetic verified authority ONLY", null,
            Uuid.CreateVersion4(), null, null, null, null, new EngagementAcceptanceSourceTimes(when, when, null, null),
            rules, [], "allowed", "not_applicable", [],
            staff.Select(member => new EngagementActualAssignmentView(member.StaffMemberId, member.UserId,
                member.Practice, member.Revision, member.RecordedAt, true, partner, when,
                DateOnly.FromDateTime(when.UtcDateTime))).ToArray(), "active", partner, when);
        var operation = await ServiceEngagementFacts.AcceptAsync(Provider, tenant, engagement, view, partner, when);
        foreach (var member in staff)
            await PracticeCommitmentFacts.CommitAsync(Provider, tenant, engagement, operation, member, partner, when);
        return (engagement, operation, view);
    }

    /// <summary>Registers one more active attest staff member in the firm directory.</summary>
    public async Task<FirmStaffMemberView> AddStaffAsync() => await _host.RegisterStaffAsync("attest");

    /// <summary>Registers the tenant in the active tenant directory so the global reactors traverse it.</summary>
    public async Task RegisterTenantAsync(Uuid? tenantId = null)
    {
        var id = tenantId ?? Tenant;
        await ProgramManagementServices.SeedAsync(Provider, new Tenant(id), tenant =>
        {
            var slug = $"directory-{id.ToString()[..8]}";
            Assert.True(tenant.Register(Uuid.CreateVersion4(), "Synthetic registered client", slug).IsSuccess);
            return tenant.ConfirmSlug(slug);
        });
    }

    /// <summary>Changes the status of a staff member at its current revision.</summary>
    public Task<FirmStaffMemberView> SetStatusAsync(FirmStaffMemberView staff, bool active) =>
        FirmStaffFacts.SetStatusAsync(Provider, staff.StaffMemberId, active,
            "Synthetic operator status reason must stay out of client receipts",
            new DateTimeOffset(2026, 10, 8, 12, 1, 0, TimeSpan.Zero),
            ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Private synthetic status operator"));

    /// <summary>Runs the locator projection of <paramref name="tenant" /> to the end of its engagement facts.</summary>
    public async Task ProjectAsync(Uuid? tenant = null)
    {
        var id = tenant ?? Tenant;
        var registration = Assert.Single(Services.GetServices<WorkloadRegistration>(),
            item => item.Name == "ActualStaffEngagementLocatorV1");
        Assert.Equal(WorkloadScope.PerTenant, registration.Scope);
        await _host.Fixture.RunProcessorUntilIdleAsync<ActualStaffEngagementLocatorProjector>(
            new TenantId(id.ToString()));
    }

    /// <summary>Runs a reactor to the end of its source; a per-tenant reactor is bound to <paramref name="tenant" />.</summary>
    public async Task RunReactorAsync(string name, Uuid? tenant = null)
    {
        Assert.Single(Services.GetServices<WorkloadRegistration>(), item => item.Name == name);
        var tenantId = new TenantId((tenant ?? Tenant).ToString());
        switch (name)
        {
            case "FirmStaffStatusReevaluationV1":
                await _host.Fixture.RunProcessorUntilIdleAsync<FirmStaffStatusReevaluationReactor>();
                break;
            case "AcceptedStaffDirectoryReconciliationV1":
                await _host.Fixture.RunProcessorUntilIdleAsync<AcceptedStaffDirectoryReconciliationReactor>(tenantId);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown staff test reactor.");
        }
    }

    /// <summary>The checkpoint of a reactor workload.</summary>
    public async Task<ProjectionCheckpoint> CheckpointAsync(string name)
    {
        var identity = name switch
        {
            "FirmStaffStatusReevaluationV1" => new CheckpointIdentity(name,
                EventStreamPattern.ForPattern(FirmStaffContent.Realm, FirmStaffRecord.Area)),
            "AcceptedStaffDirectoryReconciliationV1" => new CheckpointIdentity(name,
                EventStreamPattern.ForTenant(ServiceEngagementIndependence.Area))
                .BindTenant(new TenantId(Tenant.ToString())),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown staff test workload."),
        };
        return await Services.GetRequiredService<IProjectionCheckpointStore>().LoadAsync(identity);
    }

    /// <summary>Every event record of the engagement streams of <paramref name="tenant" />, in order.</summary>
    public async Task<List<DomainEventRecord>> SourceRecordsAsync(Uuid? tenant = null)
    {
        var records = new List<DomainEventRecord>();
        try
        {
            await foreach (var record in Services.GetRequiredService<IDomainEventReader>().ReadAsync(
                               EventStreamPattern.ForPattern((tenant ?? Tenant).ToString(),
                                   ServiceEngagementIndependence.Area), EventCursor.Start, CancellationToken.None))
                records.Add(record);
        }
        catch (InvalidOperationException)
        {
            // The in-memory store reports an unwritten pattern this way.
        }

        return records;
    }

    /// <summary>The acceptance and staff assignment records of the engagement streams, in order.</summary>
    public async Task<List<DomainEventRecord>> AcceptanceRecordsAsync(Uuid? tenant = null) =>
        (await SourceRecordsAsync(tenant)).Where(record =>
            record.Event is ServiceEngagementAcceptanceRecorded or ServiceEngagementStaffAssigned).ToList();

    /// <summary>The receipts of every engagement of <paramref name="tenant" />, in stream order.</summary>
    public async Task<List<DirectoryIndependenceReevaluated>> ReceiptsAsync(Uuid? tenant = null) =>
        (await SourceRecordsAsync(tenant)).Select(record => record.Event)
        .OfType<DirectoryIndependenceReevaluated>().ToList();

    public ValueTask DisposeAsync() => _host.DisposeAsync();

    sealed class FixtureTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
