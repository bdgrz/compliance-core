using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Models;

sealed record PreparedRiskAssertion(FirstResponseDescriptor Response, ImmutableContentRef Result,
    ImmutableContentRef? Proposal = null);
