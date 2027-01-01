using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
namespace Badger.Features.Applications.Models;

/// <summary>Whether a governed reference may name a system instance now, later, or not at all.</summary>
public enum SystemInstanceReferenceState
{
    Missing,
    /// <summary>The source exists but the tenant instance projection has not reached it.</summary>
    Pending,
    Declared,
}
