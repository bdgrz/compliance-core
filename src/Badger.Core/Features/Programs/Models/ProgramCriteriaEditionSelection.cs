using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Programs.Models;

/// <summary>A program's exact criteria edition selection as recorded at one revision.</summary>
public sealed record ProgramCriteriaEditionSelection(long Revision, Uuid EditionId,
    DateTimeOffset SelectedAt);
