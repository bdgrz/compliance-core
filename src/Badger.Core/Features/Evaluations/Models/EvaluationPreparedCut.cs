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
using Badger.Features.Evaluations.Aggregates;
namespace Badger.Features.Evaluations.Models;

/// <summary>The exact native evaluation authority used to prepare one immutable result.</summary>
sealed record EvaluationPreparedCut(EventStreamAddress Stream, ulong Version, ulong Position, string Digest)
{
    public static EvaluationPreparedCut Capture(ControlEvaluation owner) =>
        new(owner.Stream, owner.Version, owner.CommittedStreamPosition, owner.ReplayCut.Digest);
    public bool Matches(ControlEvaluation owner) => this == Capture(owner);
    public static Result Changed() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "The control evaluation authority changed while immutable content was prepared.", true));
}
