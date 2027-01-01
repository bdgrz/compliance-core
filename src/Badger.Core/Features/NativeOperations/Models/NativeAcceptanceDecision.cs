using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.NativeOperations.Models;

/// <summary>What the owner's accepted facts say about a candidate binding.</summary>
public enum NativeAcceptanceDecision
{
    /// <summary>No accepted fact carries the selected logical id; continue as a new operation.</summary>
    None,

    /// <summary>An accepted fact carries the same binding; return its original response without append.</summary>
    Replayed,

    /// <summary>An accepted fact carries the same logical id with a different binding.</summary>
    Conflict,
}
