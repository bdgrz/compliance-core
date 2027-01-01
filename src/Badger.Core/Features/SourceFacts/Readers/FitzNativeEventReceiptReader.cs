using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Cntryl.Fitz;
using Cntryl.Portia;
namespace Badger.Features.SourceFacts.Readers;

/// <summary>Reads Fitz's broker commit timestamp, bound to the complete exact native source tuple and payload.</summary>
sealed class FitzNativeEventReceiptReader(IStreamClient streams, IDomainEventSerializer serializer) : INativeEventReceiptReader
{
    public async ValueTask<DateTimeOffset> RecordedAtAsync(DomainEventRecord source, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Event.Metadata is not { IsAudit: false } expected || expected.EventId == Uuid.Empty || expected.AggregateVersion == 0)
            throw new ImmutableContentIntegrityException("A receipt requires an exact committed non-audit native event identity and version.");
        StreamReadItem? item = null;
        await foreach (var batch in streams.ReadAsync(source.Stream.ToString(), source.ResourceOffset,
                           StreamReadMode.Replay, new StreamReadOptions { BatchSize = 1 }, ct).ConfigureAwait(false))
        {
            item = batch.Items.SingleOrDefault();
            break;
        }
        if (item is null || item.Kind != StreamReadItemKind.Event)
            throw new ImmutableContentUnavailableException("The exact native event receipt is not readable from the broker yet.");
        if (item.Record is not { } record || record.Route != source.Stream.ToString() || record.Offset != source.ResourceOffset)
            throw new ImmutableContentIntegrityException("The broker receipt resolved on another concrete stream or resource offset.");
        DomainEvent actual;
        try
        { actual = serializer.Deserialize(record.Body); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        { throw new ImmutableContentIntegrityException("The broker receipt payload cannot be decoded as its exact native event."); }
        if (actual.GetType() != source.Event.GetType() || actual.Metadata is not { IsAudit: false } observed ||
            observed != expected ||
            EventKind.Of(actual) != EventKind.Of(source.Event) || ContentDigest.Sha256(actual, actual.GetType()) != ContentDigest.Sha256(source.Event, source.Event.GetType()))
            throw new ImmutableContentIntegrityException("The broker receipt differs from the exact native event identity, version, kind or payload digest.");
        if (record.Timestamp == 0 || record.Timestamp > 253402300799999UL)
            throw new ImmutableContentIntegrityException("The broker receipt has no supported commit timestamp.");
        return DateTimeOffset.FromUnixTimeMilliseconds(checked((long)record.Timestamp));
    }
}
