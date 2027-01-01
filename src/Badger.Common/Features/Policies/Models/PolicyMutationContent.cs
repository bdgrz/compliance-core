using Badger.Features.Policies.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Policies.Models;

public sealed record PolicyMutationContent(IPolicyMutationContent Change,
    SeparationOfDutiesWaiverProof? Waiver = null);
