using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Rules;

/// <summary>One complete immutable authored version and its exact previous catalog cut.</summary>
public sealed record IndependenceRuleVersionContent(EventStreamAddress Owner, Uuid RequestId, long Sequence,
    IndependenceRuleVersionView Version, ImmutableContentRef? Previous);
