using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Handlers;
using Badger.Features.Content.Persistence;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditorRequests.Tests;

public sealed class AuditorResolutionReplayTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldReplayExactCanceledResultGivenFailureContentUnavailable(bool corrupt)
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var id = await fixture.SeedRequestAsync();
        var responseId = Uuid.CreateVersion4();
        Assert.True((await fixture.DraftAsync(id, responseId)).IsSuccess);
        var admission = await fixture.ResolveAsync(id);
        Assert.True(admission.Result.IsSuccess, admission.Result.Error?.Message);
        var owner = await fixture.RequestAsync(id);
        var pending = owner.PendingResolution!;
        var failure = await fixture.Content.WriteJsonAsync(fixture.TenantId.ToString(), Uuid.CreateVersion4(),
            AuditorContent.FailureSchema, new AuditorRequestFailureProof(fixture.ProgramId, id,
                "The exact selected response cannot be materialized.", responseId, admission.CommandId,
                pending.Generation, NativeFactReference.Of(owner.Stream, pending), pending.Intent), TestContext.Current.CancellationToken);
        var command = new AbortAuditorRequestResolution(Uuid.CreateVersion4(), admission.CommandId, owner.Stream,
            pending.Generation, 0, failure);
        var context = new Cntryl.Portia.RequestContext<AbortAuditorRequestResolution>(command,
            new RequestDispatchContext(RequestActor.System));
        var first = await fixture.Handler<AbortAuditorRequestResolutionHandler>().HandleAsync(context, CancellationToken.None);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var canceled = await fixture.RequestAsync(id);
        var store = new UnreadableStore(fixture.Content, corrupt);
        var handler = ActivatorUtilities.CreateInstance<AbortAuditorRequestResolutionHandler>(fixture.Services, store);

        // Act
        var replay = await handler.HandleAsync(context, CancellationToken.None);
        var changed = await handler.HandleAsync(new Cntryl.Portia.RequestContext<AbortAuditorRequestResolution>(command with
        { FailureProof = failure with { Sha256 = new string('f', 64) } }, new RequestDispatchContext(RequestActor.System)),
            CancellationToken.None);
        var saved = await fixture.RequestAsync(id);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(((ReceiverOutcome.Applied)first.Value!).Fact, ((ReceiverOutcome.Replayed)replay.Value!).Fact);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.False(changed.Error!.IsTransient);
        Assert.Equal(canceled.CommittedStreamPosition, saved.CommittedStreamPosition);
        Assert.True(saved.IsOpen);
        Assert.Null(saved.PendingResolution);
        Assert.Equal(0, store.Reads);
    }

    sealed class UnreadableStore(IImmutableContentStore inner, bool corrupt) : IImmutableContentStore
    {
        public int Reads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema,
            string mediaType, ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);
        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default)
        {
            Reads++;
            throw corrupt ? new ImmutableContentIntegrityException("The original failure proof is corrupt.")
                : new ImmutableContentUnavailableException("The original failure proof is temporarily missing.");
        }
    }
}
