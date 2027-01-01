using Badger.Features.AccessControl.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Workforce.Rules;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Projections;

/// <summary>Explicit verified person values at one exact owner cut.</summary>
public sealed record PersonReadSnapshot(Person Owner, PersonView? View)
{
    public PersonRules Rules => new(Owner.TenantId, Owner.Id, View);
}
