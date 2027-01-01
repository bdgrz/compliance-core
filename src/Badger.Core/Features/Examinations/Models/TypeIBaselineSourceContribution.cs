using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Examinations.Models;

/// <summary>The exact references and unresolved conditions for one covered source family.</summary>
public sealed record TypeIBaselineSourceContribution(string Family,
    IReadOnlyList<TypeIBaselineSourceReference> Sources,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<string> ScopeDifferences);
