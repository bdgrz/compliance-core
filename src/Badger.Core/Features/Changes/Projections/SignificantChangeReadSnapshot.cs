using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Changes.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Changes.Aggregates;
using Badger.Features.Changes.Models;
namespace Badger.Features.Changes.Projections;

/// <summary>Explicit verified read composition, separate from the compact command owner.</summary>
public sealed record SignificantChangeReadSnapshot(SignificantChange Owner, SignificantChangeRules Rules)
{
    public SignificantChangeView? View => Rules.Current;
}
