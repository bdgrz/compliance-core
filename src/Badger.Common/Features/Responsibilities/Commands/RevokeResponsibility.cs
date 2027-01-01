using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Commands;

[Discriminator("bdgrz.responsibility.revoke", 2)]
public sealed record RevokeResponsibility(Uuid CommandId, Uuid TenantId, string RecordType, Uuid RecordId,
    Uuid VersionId, long ScopeRevision, Uuid AssignmentId, string Reason)
    : IRequest, IRbacManagementRequest, IClientManagementMutationRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;

    [JsonIgnore]
    public ResponsibilityScope Scope => new(RecordType, RecordId, VersionId, ScopeRevision);
}
