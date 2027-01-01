using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Services;

/// <summary>Authenticates an engagement reactor checkpoint before any durable effect.</summary>
static class EngagementNativeSource
{
    public static async Task VerifyAsync<T>(ISourceFactResolver sources, IImmutableContentStore content,
        EventStreamAddress stream, ulong offset, T trigger, CancellationToken ct) where T : DomainEvent, INativeOperationFact
    {
        if (!Uuid.TryParse(stream.Realm, out var tenant) || !Uuid.TryParse(stream.Resource, out var engagement) ||
            stream != new ServiceEngagementIndependence(tenant, engagement).Stream || trigger.Metadata is null ||
            trigger.Metadata.AggregateId != new ServiceEngagementIndependence(tenant, engagement).Id ||
            trigger.Operation.Owner != stream)
            throw new SourceFactVerificationException("An engagement checkpoint requires its exact native scope.");
        var (_, actual, _) = await SourceFactProofs.BuildAsync<T>(sources, content, stream.Realm,
            NativeFactReference.Of(stream, trigger), offset, ct).ConfigureAwait(false);
        if (actual.Metadata != trigger.Metadata || ContentDigest.Sha256(actual, typeof(T)) != ContentDigest.Sha256(trigger, typeof(T)))
            throw new SourceFactVerificationException("The engagement checkpoint differs from its committed payload or complete metadata.");
    }
}
