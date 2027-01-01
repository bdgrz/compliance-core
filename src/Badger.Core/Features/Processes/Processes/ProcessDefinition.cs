using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Processes.Processes;

/// <summary>
/// Code-side definition of one catalog process: its root source fact kinds, ordered stages, abort receivers and
/// the factory that turns a (receiver, target) step of a record into the typed receiver command. The factory
/// receives the deterministic command id for that step; the driver chooses it and the receiver must use it.
/// </summary>
public sealed record ProcessDefinition(string Name, IReadOnlyList<string> RootSourceEvents, bool Ordered,
    IReadOnlyList<ProcessStageDefinition> Stages, IReadOnlyList<string> Abort,
    ProcessReceiverFactory CreateReceiver);
