using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.SourceUse.Processes;

/// <summary>Shared provenance and closed results of the generic source-use receivers.</summary>
public static class SourceUseReceiverSupport
{
    /// <summary>
    ///     Provenance of a receiver fact: it copies the root header of the frozen intent and names the receiver's own
    ///     stream as emitting, affected and expected-revision owner.
    /// </summary>
    public static OperationProvenance Child(Uuid commandId, string commandKind, Uuid causationEventId,
        DurableIntentHeader header, EventStreamAddress owner, DateTimeOffset acceptedAt)
    {
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(owner);
        return new OperationProvenance(commandId, header.RootOperationId, causationEventId, commandKind,
            header.OriginalActor, owner, header.Episode, header.OriginalExpectedRevision, header.AuthoredIntentSha256,
            acceptedAt, owner, owner, header.FirstOwner);
    }

    /// <summary>The closed result of a receiver that proved its operation is a terminal no-op.</summary>
    public static Result<ReceiverOutcome> Superseded(string reason, NativeFactReference? evidence) =>
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Superseded(reason, evidence));

    /// <summary>The closed result of a receiver that appended its fact.</summary>
    public static Result<ReceiverOutcome> Applied(NativeFactReference fact) =>
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(fact));

    /// <summary>The closed result of a receiver that found its exact fact already accepted.</summary>
    public static Result<ReceiverOutcome> Replayed(NativeFactReference fact) =>
        Result<ReceiverOutcome>.Success(new ReceiverOutcome.Replayed(fact));

    /// <summary>A changed intent or invalid proof: a permanent conflict that quarantines the process.</summary>
    public static Result<ReceiverOutcome> Permanent(string message) =>
        Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, message, false));

    /// <summary>A dependency or projection that is not visible yet: the process retries the step.</summary>
    public static Result<ReceiverOutcome> Transient(string message) =>
        Result<ReceiverOutcome>.Failure(new RequestError(RequestErrorKind.Conflict, message, true));
}
