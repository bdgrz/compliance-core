using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Workforce.Models;
namespace Badger.Features.SourceFacts.Contracts;

/// <summary>Reads and verifies concrete native source events by their exact broker position.</summary>
public interface ISourceFactResolver
{
    /// <summary>Reads the event at one resource position with its locator. Audit records are never resolved.</summary>
    /// <exception cref="SourceFactVerificationException">The record is missing, an audit record, or lacks offsets.</exception>
    Task<ResolvedSourceFact> ResolveAsync(EventStreamAddress stream, ulong resourcePosition,
        CancellationToken ct = default);

    /// <summary>
    /// Re-reads the exact record named by the proof and returns a trusted proof only when stream, realm, event id,
    /// kind, positions, aggregate version and payload digest all match.
    /// </summary>
    /// <exception cref="SourceFactVerificationException">Any part of the proof does not match the stored record.</exception>
    Task<VerifiedSourceProof<TEvent>> VerifyAsync<TEvent>(SourceFactProof<TEvent> proof,
        CancellationToken ct = default) where TEvent : DomainEvent;
}
