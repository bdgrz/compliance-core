using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Evidence.Models;

public sealed record EvidenceRedactionPreparationFact(Uuid PreparationId, long Revision,
    EvidenceRedactionSourceCapsule Original, EvidenceRedactionSourceCapsule Derived,
    string Provenance, string Reason, ActorReference PreparedBy, DateTimeOffset PreparedAt);
