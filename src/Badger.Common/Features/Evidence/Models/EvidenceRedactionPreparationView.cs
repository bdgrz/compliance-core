using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Evidence.Models;

public sealed record EvidenceRedactionPreparationView(Uuid PreparationId, long Revision,
    EvidenceRedactionArtifactView Original, EvidenceRedactionArtifactView Derived,
    string Provenance, string Reason, ActorReference PreparedBy, DateTimeOffset PreparedAt);
