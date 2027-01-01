using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>
///     The canonical authored content of one admitted response draft: the normalized summary and evidence, whether the
///     request required an independent internal review, and the original author. The response owner never loads the
///     live request, so the review policy is frozen here at admission.
/// </summary>
public sealed record AuditorResponseDraftContent(Uuid ProgramId, Uuid RequestId, Uuid ResponseId, string Summary,
    IReadOnlyList<Uuid> EvidenceArtifactIds, bool RequiresInternalReview, Uuid AuthorMemberId, string AuthorDisplay,
    DateTimeOffset At);
