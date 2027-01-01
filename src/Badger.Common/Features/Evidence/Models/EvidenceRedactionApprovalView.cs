using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Evidence.Models;

public sealed record EvidenceRedactionApprovalView(Uuid ApprovalId, long Revision,
    Uuid PreparationId, long PreparedRevision, ActorReference ApprovedBy,
    DateTimeOffset ApprovedAt, bool SeparationOfDutiesWaived, Uuid? SeparationOfDutiesWaiverId);
