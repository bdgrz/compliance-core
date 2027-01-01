using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Services;

/// <summary>Shared construction of the provenance and first-response guards of access review root operations.</summary>
static class AccessReviewOperation
{
    /// <summary>The episode of every first-owner access review operation.</summary>
    public const string InitialEpisode = "initial";

    /// <summary>The provenance of a root access review operation on its own owner stream.</summary>
    public static OperationProvenance Provenance(Uuid logicalId, string commandKind, EventStreamAddress owner,
        ActorReference actor, long? expectedRevision, string intentDigest, DateTimeOffset acceptedAt) => new(
        logicalId, logicalId, null, commandKind, actor, owner, InitialEpisode,
        expectedRevision is { } expected ? (ulong)expected : null, intentDigest, acceptedAt, owner, owner, owner);

    /// <summary>Turns a passed guard and the prepared response into the first response, or the guard failure.</summary>
    public static Result<FirstResponseDescriptor> Prepare(Result guard, FirstResponseDescriptor? response,
        string changedMessage)
    {
        if (!guard.IsSuccess)
            return Result<FirstResponseDescriptor>.Failure(guard.Error!);
        return response is null
            ? Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict, changedMessage,
                true))
            : Result<FirstResponseDescriptor>.Success(response);
    }

    /// <summary>A stale owner revision as a conflict naming the current revision.</summary>
    public static Result Stale(string record, long currentRevision) => Result.Failure(
        VersionedRecordRules.StaleRevision(record, currentRevision).ToRequestError());

    public static Result Failure(RequestErrorKind kind, string message) =>
        Result.Failure(new RequestError(kind, message));
}
