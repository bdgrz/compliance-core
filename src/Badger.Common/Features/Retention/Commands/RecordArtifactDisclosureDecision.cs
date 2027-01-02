using Cntryl.Portia;

namespace Badger.Features.Retention.Commands;

/// <summary>Internal reaction: records the artifact owner's release or refusal on the requested disclosure.</summary>
[Discriminator("bdgrz.retention.record-artifact-disclosure-decision", 1)]
public sealed record RecordArtifactDisclosureDecision(Uuid TenantId, Uuid DisclosureId, bool Released,
    string? RefusalReason) : IRequest;
