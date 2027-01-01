using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.AdvisorCollaboration.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Models;

/// <summary>The precise local native authority against which immutable feasibility was prepared.</summary>
sealed record AdvisorPreparedCut(EventStreamAddress Stream, ulong Version, ulong Position, string Digest)
{
    public static AdvisorPreparedCut? Capture(Aggregate owner) => owner switch
    {
        AdvisorHandoff value => new(value.Stream, value.Version, value.CommittedStreamPosition, value.ReplayCut.Digest),
        AdvisorFeedbackThread value => new(value.Stream, value.Version, value.CommittedStreamPosition, value.ReplayCut.Digest),
        _ => null,
    };

    public bool Matches(Aggregate owner) => this == Capture(owner);

    public static Result Changed() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "The advisor native authority changed while immutable content was prepared.", true));
}
