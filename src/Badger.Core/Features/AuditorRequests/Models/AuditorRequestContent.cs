using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.AuditorRequests.Models;

/// <summary>The request terms captured from the auditor or assigned Attest collaborator.</summary>
public sealed record AuditorRequestContent(
    Uuid ExaminationId,
    string Source,
    string ExternalReference,
    string Wording,
    string Scope,
    string Priority,
    Uuid OwnerMemberId,
    DateOnly DueOn,
    bool RequiresInternalReview);
