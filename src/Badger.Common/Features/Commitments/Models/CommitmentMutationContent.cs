using Badger.Features.Commitments.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentMutationContent(IReadOnlyList<ICommitmentMutationContent> Changes,
    IReadOnlyList<SeparationOfDutiesWaiverProof>? Waivers = null, ICommitmentMutationContent? Receipt = null);
