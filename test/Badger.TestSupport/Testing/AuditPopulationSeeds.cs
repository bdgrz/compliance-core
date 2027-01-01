using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Tests.Features.AccessControl.Tests;
namespace Badger.Tests.Testing;

/// <summary>Publishes explicit occupied inline legacy fixture facts; every subsequent read uses the production history reader.</summary>
static class AuditPopulationSeeds
{
    public static async Task AppendLegacyAsync(IEventStore events, AuditPopulationRules rules, ulong position = 0)
    {
        var pending = rules.PendingChanges.ToArray();
        var first = rules.Revision - pending.Length;
        for (var index = 0; index < pending.Length; index++)
            DomainEventSeed.Attach(pending[index], rules.Id, (ulong)(first + index + 1));
        await events.AppendAsync(rules.Stream, position, pending);
        rules.ClearPendingChanges();
    }
}
