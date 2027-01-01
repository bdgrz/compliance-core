using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Evidence.Models;

public sealed record EvidenceRedactionApprovalFact(Uuid ApprovalId, long Revision,
    Uuid PreparationId, long PreparedRevision, ulong DerivedSourcePosition, DateTimeOffset DerivedAvailableAt,
    ActorReference ApprovedBy, DateTimeOffset ApprovedAt, EvidenceRedactionWaiverSnapshot? SeparationOfDutiesWaiver = null);
