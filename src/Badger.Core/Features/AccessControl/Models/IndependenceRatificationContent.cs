using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>One immutable personal decision linked to its exact previous monotonic activation.</summary>
public sealed record IndependenceRatificationContent(EventStreamAddress Owner, Uuid RequestId, long Sequence,
    IndependenceRuleRatificationView Ratification, ImmutableContentRef? Previous);
