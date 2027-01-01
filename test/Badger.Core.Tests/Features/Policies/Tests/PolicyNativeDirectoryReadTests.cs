using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Readers;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SourceUse.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Events;
using Badger.Features.Policies.Handlers;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Policies.Tests;

public sealed class PolicyNativeDirectoryReadTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldFailWholePageGivenUnreadableNativePolicyContent(bool unavailable)
    {
        // Arrange
        await using var source = new PolicySourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var first = await SeedAsync(source, tenant, program, "POL-A");
        var second = await SeedAsync(source, tenant, program, "POL-B");
        var native = Assert.IsType<PolicyDraftCreated>(Assert.Single(await source.FactsAsync(tenant, second)));
        var kv = new InMemoryKvClient();
        var directory = new FitzPolicyDirectory(kv, source.Policies);
        await ProjectAsync(directory, source, tenant);
        var bad = new UnreadableContent(source.Content, native.Header.Content.ContentId, unavailable);
        var reads = new PolicyReader(source.Reader, source.Events, bad);
        var queried = new FitzPolicyDirectory(kv, reads);
        var handler = new ListPoliciesHandler(queried, new PolicyDirectoryReadConsistency(queried, source.Events), source.Clock);
        var before = await source.Reader.HydrateAsync(new Policy(tenant, second), TestContext.Current.CancellationToken);

        // Act
        var result = await handler.HandleAsync(new Cntryl.Portia.RequestContext<ListPolicies>(new ListPolicies(tenant, program, 50)),
            CancellationToken.None);
        var after = await source.Reader.HydrateAsync(new Policy(tenant, second), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
        Assert.Equal(1, bad.RejectedReads);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.True((await source.Policies.ReadAsync(tenant, program, first, TestContext.Current.CancellationToken)).IsVisible);
    }

    [Fact]
    public async Task ShouldRejectCrossProgramCursorAndHideForeignTenantGivenNativeDiscoveryIndex()
    {
        // Arrange
        await using var source = new PolicySourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var otherProgram = Uuid.CreateVersion4();
        await SeedAsync(source, tenant, program, "POL-A");
        await SeedAsync(source, tenant, program, "POL-B");
        await SeedAsync(source, tenant, otherProgram, "POL-OTHER");
        var directory = new FitzPolicyDirectory(new InMemoryKvClient(), source.Policies);
        await ProjectAsync(directory, source, tenant);

        // Act
        var first = await directory.ListProgramAsync(tenant, program, 1, null, TestContext.Current.CancellationToken);
        var second = await directory.ListProgramAsync(tenant, program, 1, first.NextCursor, TestContext.Current.CancellationToken);
        var foreign = await directory.ListProgramAsync(Uuid.CreateVersion4(), program, 50, null, TestContext.Current.CancellationToken);
        var invalid = await Assert.ThrowsAsync<KvDirectoryQueryException>(() =>
            directory.ListProgramAsync(tenant, otherProgram, 1, first.NextCursor, TestContext.Current.CancellationToken).AsTask());

        // Assert
        Assert.Single(first.Items);
        Assert.Single(second.Items);
        Assert.Equal(["POL-A", "POL-B"], first.Items.Concat(second.Items).Select(item => item.Identifier));
        Assert.Empty(foreign.Items);
        Assert.NotNull(invalid);
    }

    static async Task<Uuid> SeedAsync(PolicySourceFixture source, Uuid tenant, Uuid program, string identifier)
    {
        var id = Policy.IdFor(tenant, program, identifier);
        var rules = new PolicyRules(tenant, id);
        var actor = Uuid.CreateVersion4();
        Assert.True(rules.Create(program, id, identifier, new PolicyContent(identifier, "Govern access",
            PolicyAudience.CoreSecurity, null, 12, "The policy body", null, "Owner", []),
            ActorReference.ForMember(actor, "Author"), actor, source.Clock.Now).IsSuccess);
        await source.SeedAsync(rules);
        return id;
    }

    static async Task ProjectAsync(FitzPolicyDirectory directory, PolicySourceFixture source, Uuid tenant)
    {
        var facts = new List<DomainEvent>();
        var cursor = EventCursor.Start;
        await foreach (var record in source.Events.ReadAsync(EventStreamPattern.ForPattern(tenant.ToString(), "policies"),
            EventCursor.Start, CancellationToken.None))
        {
            facts.Add(record.Event);
            cursor = record.NextCursor;
        }
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(
            FitzPolicyDirectory.ProjectorName, EventStreamPattern.ForPattern(tenant.ToString(), "policies")), ProjectionCheckpoint.Start));
        foreach (var fact in facts)
            await directory.ApplyAsync(fact);
        await batch.CommitAsync(new ProjectionCheckpoint(cursor));
    }

    sealed class UnreadableContent(IImmutableContentStore inner, Uuid failedId, bool unavailable) : IImmutableContentStore
    {
        public int RejectedReads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) => inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default)
        {
            if (reference.ContentId != failedId)
                return inner.ReadVerifiedAsync(realm, reference, ct);
            RejectedReads++;
            throw unavailable ? new ImmutableContentUnavailableException("The immutable policy is temporarily absent.")
                : new ImmutableContentIntegrityException("The immutable policy digest differs.");
        }
    }
}
