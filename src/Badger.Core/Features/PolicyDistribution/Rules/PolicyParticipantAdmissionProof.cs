using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.PolicyDistribution.Rules;

/// <summary>
///     The source proofs a participant result selected from its campaign at admission: the launch fact that froze the
///     exact material, the audience fact that included the person, and the facts the campaign derived from its
///     sources, the performing workforce person and whether the recorder acted on the person's behalf.
/// </summary>
public sealed record PolicyParticipantAdmissionProof(NativeFactReference Material, NativeFactReference Audience,
    ActorReference? Performer, bool RecordedOnBehalf);
