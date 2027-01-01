using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Risks.Models;

public sealed record FrozenRiskEvaluationMutation(RiskEvaluationView Before, RiskEvaluationView After,
    RiskEvaluationAuthorityHeader Header, ImmutableContentRef Change, ImmutableContentRef CurrentAuthority,
    object Mutation, string CommandKind);
