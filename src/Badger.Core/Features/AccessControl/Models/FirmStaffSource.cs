using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.AccessControl.Models;

/// <summary>Verifies actual broker checkpoint tuple and bytes before staff reaction or projection effects.</summary>
static class FirmStaffSource
{
    public static async Task VerifyAsync<TEvent>(ISourceFactResolver sources, IImmutableContentStore content,
        EventStreamAddress stream, ulong offset, TEvent trigger, CancellationToken ct) where TEvent : DomainEvent, INativeOperationFact
    {
        if (!Uuid.TryParse(stream.Resource, null, out var id) || stream != new FirmStaffRecord(id).Stream ||
            trigger.Metadata is null || trigger.Metadata.AggregateId != new FirmStaffRecord(id).Id ||
            trigger.Operation.Owner != stream)
            throw new SourceFactVerificationException("A staff source requires its exact global staff-record identity.");
        var (_, actual, _) = await SourceFactProofs.BuildAsync<TEvent>(sources, content, FirmStaffContent.Realm,
            NativeFactReference.Of(stream, trigger), offset, ct).ConfigureAwait(false);
        if (actual.Metadata != trigger.Metadata || ContentDigest.Sha256(actual, typeof(TEvent)) !=
            ContentDigest.Sha256(trigger, typeof(TEvent)))
            throw new SourceFactVerificationException("The staff checkpoint differs from its actual committed payload and metadata.");
    }
}
