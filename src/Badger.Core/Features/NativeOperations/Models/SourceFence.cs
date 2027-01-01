using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Workforce.Models;
namespace Badger.Features.NativeOperations.Models;

/// <summary>
///     The extent of the committed facts a composed read folded: how many facts of its scope it read and the id of
///     the last one. Two reads of unchanged scope return equal fences, so a caller can prove a snapshot did not
///     change between two reads.
/// </summary>
public sealed record SourceFence(long Facts, Uuid? LastEventId);
