using Cntryl.Portia;
using Badger.Features.Policies.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Policies.Models;

public sealed record PolicyDraftCreatedContent(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    Uuid CreateRequestId, string Identifier, PolicyContent Content, string ContentSha256,
    ActorReference Actor, Uuid ActorMemberId, DateTimeOffset ChangedAt) : IPolicyMutationContent;
