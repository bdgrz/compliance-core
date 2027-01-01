using System.Text.Json.Serialization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Responsibilities.Queries;

[Discriminator("bdgrz.responsibilities.list", 1)]
public sealed record ListResponsibilities(Uuid TenantId, string RecordType, Uuid RecordId,
    Uuid VersionId, long ScopeRevision, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ResponsibilitySetView>, ITenantAccessRequest, ICallable
{
    [JsonIgnore]
    public ResponsibilityScope Scope => new(RecordType, RecordId, VersionId, ScopeRevision);
}
