using Badger.Features.AccessControl.Models;
using Badger.Features.Boundaries.Contracts;
namespace Badger.Features.Boundaries.Models;

public sealed record BoundaryMutationContent(IReadOnlyList<IBoundaryMutationContent> Changes,
    IReadOnlyList<SeparationOfDutiesWaiverProof>? Waivers = null, IBoundaryMutationContent? Receipt = null);
