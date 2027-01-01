using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.Evidence.Models;

public sealed record EvidenceRedactionRejectionFact(Uuid ReviewId, long Revision, Uuid PreparationId,
    long PreparedRevision, ulong DerivedSourcePosition, DateTimeOffset DerivedAvailableAt,
    ActorReference ReviewedBy, DateTimeOffset ReviewedAt, string Comments,
    EvidenceRedactionWaiverSnapshot? SeparationOfDutiesWaiver = null);
