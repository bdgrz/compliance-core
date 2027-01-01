using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Processes.Models;
namespace Badger.Features.Processes.Processes;

/// <summary>
///     Builds the typed receiver command of one step, or null when the step does not apply to this record (for
///     example the receivers a transition kind did not select). It may read the record's frozen intent and prior
///     receiver facts, and resolves what it needs from the scoped provider of the driver.
/// </summary>
public delegate ValueTask<IRequest<ReceiverOutcome>?> ProcessReceiverFactory(ProcessStep step,
    IServiceProvider services, CancellationToken ct);
