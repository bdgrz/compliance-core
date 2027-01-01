using Badger.Features.Work.Models;
using Badger.Features.Policies.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Policies.Rules;

public sealed record FrozenPolicyMutation(PolicyAuthorityHeader Header, ImmutableContentRef Change, ImmutableContentRef Authority);
