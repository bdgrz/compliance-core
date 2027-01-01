using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;

namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>A name admission lost to an already committed legacy identity, which can never be recreated as a new line.</summary>
public sealed record MethodologyTemplateLegacyCreationConflictProofs(SourceFactProof<MethodologyTemplateNameClaimed> Claim,
    SourceFactProof<MethodologyTemplateCreated> ExistingCreation);
