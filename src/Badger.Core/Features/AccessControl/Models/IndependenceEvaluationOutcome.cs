using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.AccessControl.Models;

/// <summary>
///     The aggregate compatibility result of evaluating recent nonattest services. A recorded partner
///     evaluation can allow acceptance of a conditionally compatible result without changing that result.
/// </summary>
public enum IndependenceEvaluationOutcome
{
    Compatible,
    ConditionallyCompatible,
    Impaired,
}
