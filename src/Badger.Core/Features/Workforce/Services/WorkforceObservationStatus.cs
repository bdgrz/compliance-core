using Badger.Features.Applications.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Services;

/// <summary>Derives an observation's status from its closure: open until resolved or dismissed.</summary>
public static class WorkforceObservationStatus
{
    public static string Of(WorkforceObservationResolutionView? resolution) =>
        resolution?.Resolution ?? "open";
}
