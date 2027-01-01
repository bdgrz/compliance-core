using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Cntryl.Fitz;
using Cntryl.Portia;
namespace Badger.Features.SourceFacts.Models;

/// <summary>
/// Resolves source facts through a global selector, the only READ scope that reports global offsets. The concrete
/// source route and resource position must both match before a record is deserialized.
/// </summary>
sealed class FitzSourceFactResolver(IStreamClient streams, IDomainEventSerializer serializer) : ISourceFactResolver
{
    public async Task<ResolvedSourceFact> ResolveAsync(EventStreamAddress stream, ulong resourcePosition,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var record = await FindAsync(stream, resourcePosition, ct).ConfigureAwait(false);
        if (record.RealmOffset is not { } realmOffset || record.GlobalOffset is not { } globalOffset)
            throw new SourceFactVerificationException("The broker did not report realm and global offsets.");
        DomainEvent domainEvent;
        try
        {
            domainEvent = serializer.Deserialize(record.Body);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new SourceFactVerificationException($"The source record cannot be deserialized: {exception.Message}");
        }
        return SourceFactVerifier.Build(stream, resourcePosition, realmOffset, globalOffset, domainEvent);
    }

    async Task<StreamRecord> FindAsync(EventStreamAddress stream, ulong resourcePosition, CancellationToken ct)
    {
        var concrete = stream.ToString();
        var selector = $"stream://*/{stream.Area}/{stream.Resource}";
        ulong next = 0;
        await foreach (var batch in streams.ReadAsync(selector, next, StreamReadMode.Replay,
                           new StreamReadOptions { BatchSize = 256 }, ct).ConfigureAwait(false))
        {
            ct.ThrowIfCancellationRequested();
            if (batch.FromOffset != next || batch.NextOffset < next)
                throw new SourceFactVerificationException("The source selector returned a non-contiguous replay cursor.");
            foreach (var item in batch.Items)
            {
                var candidate = item.Kind == StreamReadItemKind.Event ? item.Record : null;
                if (candidate is not null && candidate.Offset == resourcePosition &&
                    string.Equals(candidate.Route, concrete, StringComparison.Ordinal))
                    return candidate;
            }
            if (batch.CaughtUp)
                break;
            if (batch.NextOffset <= next)
                throw new SourceFactVerificationException("The source selector cannot make verified global progress.");
            next = batch.NextOffset;
        }
        throw new SourceFactUnavailableException($"No record exists at {concrete} offset {resourcePosition}.");
    }

    public async Task<VerifiedSourceProof<TEvent>> VerifyAsync<TEvent>(SourceFactProof<TEvent> proof,
        CancellationToken ct = default) where TEvent : DomainEvent
    {
        ArgumentNullException.ThrowIfNull(proof);
        var fact = await ResolveAsync(proof.Source, proof.PhysicalPosition, ct).ConfigureAwait(false);
        return SourceFactVerifier.Verify(proof, fact);
    }
}
