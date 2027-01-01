using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>Exact admitted name claim and the committed immutable line creation that refused its intent.</summary>
public sealed record MethodologyTemplateCreationConflictProofs(SourceFactProof<MethodologyTemplateNameClaimed> Claim,
    SourceFactProof<MethodologyTemplateCreatedV4> ExistingCreation);
