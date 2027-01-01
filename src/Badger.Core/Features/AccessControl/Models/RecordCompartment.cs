using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Models;

/// <summary>The independence compartment a client record belongs to.</summary>
public enum RecordCompartment
{
    Shared,
    AdvisoryWorkingNotes,
    AttestInternal,
}
