using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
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
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>
///     The complete terms of a request after one accepted recording, revision or assignment, with the reason and the
///     attributable decision that produced them. It is verified immutable content: the request owner references it and
///     never copies it into an event.
/// </summary>
public sealed record AuditorRequestTermsContent(Uuid ProgramId, Uuid ExaminationId, string Source, string ExternalReference,
    string Wording, string Scope, string Priority, Uuid OwnerMemberId, DateOnly DueOn, bool RequiresInternalReview,
    string Reason, Uuid ActorMemberId, string ActorDisplay, DateTimeOffset At);
