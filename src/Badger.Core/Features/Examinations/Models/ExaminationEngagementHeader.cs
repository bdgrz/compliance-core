using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Models;

/// <summary>Current scalar engagement authority; terms, contacts, sources and history remain immutable content.</summary>
public sealed record ExaminationEngagementHeader(Uuid ProgramId, string EngagementType, Uuid BoundaryId,
    string Status, long Revision, Uuid? BaselineId, long BaselineRevision);
