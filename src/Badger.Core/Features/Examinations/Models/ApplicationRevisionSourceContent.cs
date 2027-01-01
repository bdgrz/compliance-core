using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
namespace Badger.Features.Examinations.Models;

sealed record ApplicationRevisionSourceContent(Uuid TenantId, Uuid ApplicationId,
    long Revision, string Name, string Purpose, string? OwnerReference, string SourceKind,
    string SourceIdentifier, bool HasSystemInstances, IReadOnlyList<string> Unresolved,
    Uuid LastChangedByMemberId, string LastChangedByDisplay, ActorReference Actor,
    DateTimeOffset LastChangedAt, string ChangeKind, Uuid? SystemInstanceId,
    SystemInstanceView? SystemInstance, string? Classification,
    string? ApplicationKind, string? Criticality, bool IsRestricted,
    Uuid? SystemOwnerPersonId, Uuid? AccessOwnerPersonId);
