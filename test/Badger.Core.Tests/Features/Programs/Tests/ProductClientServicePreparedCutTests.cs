using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Programs.Tests;

public sealed class ProductClientServicePreparedCutTests
{
    [Fact]
    public async Task ShouldFenceCoherentOtherSavedPrefixGivenPrepareAndExecutorUseDifferentSources()
    {
        // Arrange
        await using var first = new ProductClientServiceFixture();
        var tenant = Uuid.CreateVersion4();
        var service = Uuid.CreateVersion4();
        var rules = new ProductClientServiceRules(tenant, service);
        var member = Uuid.CreateVersion4();
        var at = new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero);
        Assert.True(rules.Create(Uuid.CreateVersion4(), "Payroll", "Process payroll", "Operations", member, "Author", at).IsSuccess);
        Assert.Null(rules.Revise(1, "Second", "Purpose", "Owner", member, "Author", at.AddMinutes(1)));
        Assert.Null(rules.Revise(2, "Third", "Purpose", "Owner", member, "Author", at.AddMinutes(2)));
        await first.PublishAsync(rules);
        var original = await first.Services.HistoryAsync(tenant, service, TestContext.Current.CancellationToken);
        var facts = original.Facts.ToArray();
        var intermediate = Assert.IsType<ClientServiceRevised>(facts[1]);
        var changed = intermediate with { };
        changed.AttachMetadata(intermediate.Metadata with { CausationId = Uuid.CreateVersion4() });
        facts[1] = changed;
        var events = new InMemoryEventStore();
        await events.AppendAsync(original.Owner.Stream, 0, facts, TestContext.Current.CancellationToken);
        await using var second = new ProductClientServiceFixture(events);
        var other = await second.Services.HistoryAsync(tenant, service, TestContext.Current.CancellationToken);
        Assert.Equal(original.Owner.Version, other.Owner.Version);
        Assert.Equal(original.Owner.CommittedStreamPosition, other.Owner.CommittedStreamPosition);
        Assert.Equal(original.Owner.NativeCut.Digest, other.Owner.NativeCut.Digest);
        Assert.NotEqual(original.Owner.NativeCut.MetadataDigest, other.Owner.NativeCut.MetadataDigest);
        Assert.Equal(original.Owner.CurrentContent, other.Owner.CurrentContent);
        Assert.Equal(original.Owner.ProgramId, other.Owner.ProgramId);
        var actor = ProgramManagementServices.Actor(Uuid.CreateVersion4());
        var request = new ReviseClientService(Uuid.CreateVersion4(), tenant, service, 3, "Fourth", "Purpose", "Owner");
        var mixed = new ProductClientServiceOperations(new NativeOperationExecutor(first.Reader, second.Executor, first.Content),
            first.Reader, first.Content, TimeProvider.System);

        // Act
        var refused = await mixed.ReviseAsync(new RequestContext<ReviseClientService>(request, actor), CancellationToken.None);
        var afterRefusal = await second.Services.HistoryAsync(tenant, service, TestContext.Current.CancellationToken);
        var current = new ProductClientServiceOperations(new NativeOperationExecutor(second.Reader, second.Executor, first.Content),
            second.Reader, first.Content, TimeProvider.System);
        var retried = await current.ReviseAsync(new RequestContext<ReviseClientService>(request, actor), CancellationToken.None);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.True(refused.Error!.IsTransient);
        Assert.Equal(3, afterRefusal.Facts.Count);
        Assert.True(retried.IsSuccess, retried.Error?.Message);
        Assert.Equal(4, (await second.Services.HistoryAsync(tenant, service, TestContext.Current.CancellationToken)).Facts.Count);
    }
}
