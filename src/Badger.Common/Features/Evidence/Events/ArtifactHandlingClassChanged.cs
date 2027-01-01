using Cntryl.Portia;
using Badger.Features.AccessControl.Models;

namespace Badger.Features.Evidence.Events;

[Discriminator("bdgrz.evidence.artifact.handling-class-changed", 1)]
public sealed record ArtifactHandlingClassChanged(Uuid TenantId, Uuid ArtifactId, long Revision,
    Uuid CommandId, long OriginalExpectedRevision, string AuthoredIntentSha256, string PreviousClass,
    string HandlingClass, string Rationale, ActorReference ChangedBy, DateTimeOffset ChangedAt) : DomainEvent;
