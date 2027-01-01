using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Processes.Models;
using Badger.Tests;
namespace Badger.Tests.Features.Processes.Tests;

/// <summary>Records every dispatched receiver command and scripts its outcome.</summary>
sealed class ProbeReceiveRecorder
{
    readonly List<ProbeReceive> _calls = [];
    readonly Dictionary<string, Func<ProbeReceive, Result<ReceiverOutcome>>> _scripts = [with(StringComparer.Ordinal)];

    public IReadOnlyList<ProbeReceive> Calls => _calls;

    public void Script(string receiver, Func<ProbeReceive, Result<ReceiverOutcome>> outcome) =>
        _scripts[receiver] = outcome;

    public Result<ReceiverOutcome> Handle(ProbeReceive command)
    {
        _calls.Add(command);
        return _scripts.TryGetValue(command.Receiver, out var script)
            ? script(command)
            : Result<ReceiverOutcome>.Success(new ReceiverOutcome.Applied(new(
                new EventStreamAddress("tenant-a", "targets", command.Target ?? command.Receiver), command.CommandId, 1)));
    }
}
