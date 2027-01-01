using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
namespace Badger.Features.PolicyDistribution.Models;

/// <summary>A workforce person whose frozen roster facts match a campaign audience rule.</summary>
public sealed record RosterMatch(Uuid PersonId, string DisplayName, string WorkerType,
    string? Department, DateOnly StartDate);
