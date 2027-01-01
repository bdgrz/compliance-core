using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>
///     What a resolution reads from one response: the exact delivered version, the outcome of its external disposition
///     and the disposition fact, or the permanent reason the response cannot be held. These are the required facts of the
///     resolution use and are verified content.
/// </summary>
public sealed record ResponseResolutionFacts(Uuid ResponseId, int DeliveredVersion, string Outcome,
    NativeFactReference? DispositionFact, string? Refusal);
