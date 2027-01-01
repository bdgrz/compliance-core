using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Remediation.Tests;

public sealed class CorrectiveActionMaterializationContentTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldClassifyImmutableAdmissionFailureGivenMaterializationContentIsUnavailableOrCorrupt(bool unavailable)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await using var provider = fixture.Provider;
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var findingId = Uuid.CreateVersion4();
        var actionId = Uuid.CreateVersion4();
        var target = new CorrectiveAction(fixture.TenantId, fixture.ProgramId, findingId, actionId);
        var command = new MaterializeCorrectiveAction(Uuid.CreateVersion4(), new NativeFactReference(
            new FindingAggregate(fixture.TenantId, fixture.ProgramId, findingId).Stream, Uuid.CreateVersion4(), 1),
            target.Stream, actionId, 1, 0, NativeFacts.Ref(), findingId, actionId);
        var handler = new MaterializeCorrectiveActionHandler(services.GetRequiredService<IAggregateReader>(),
            services.GetRequiredService<IAggregateExecutor>(), new UnreadableContent(unavailable), TimeProvider.System, services.GetRequiredService<IDomainEventReader>());

        // Act
        var result = await handler.HandleAsync(new RequestContext<MaterializeCorrectiveAction>(command,
            RequestActor.System), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal(unavailable, result.Error.IsTransient);
        Assert.False((await fixture.ActionAsync(findingId, actionId)).IsMaterialized);
    }

    sealed class UnreadableContent(bool unavailable) : IImmutableContentStore
    {
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            throw new InvalidOperationException("No content can be written from an unverified admission.");
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default) => Task.FromException<ReadOnlyMemory<byte>>(unavailable
                ? new ImmutableContentUnavailableException("The admission is temporarily absent.")
                : new ImmutableContentIntegrityException("The admission has a different digest."));
    }
}
