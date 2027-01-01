using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Features.Processes.Processes;

/// <summary>
///     Builds the receiver command of one admitted child kind of <see cref="IndependentChildMaterializationProcess" />.
///     Each owner that admits an independent child registers its own implementation, so the shared process definition
///     never changes when another owner joins it.
/// </summary>
public interface IChildMaterializationReceiver
{
    /// <summary>The receiver name this implementation serves, as listed by the process stage.</summary>
    string Receiver { get; }

    /// <summary>Builds the typed receiver command of the step, or null when the record is not of this child kind.</summary>
    ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep processStep, IServiceProvider services,
        CancellationToken ct);
}
