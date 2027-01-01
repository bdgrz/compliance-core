using Cntryl.Portia;
using System.Text.Json.Serialization;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application.change.preview", 1)]
public sealed record PreviewApplicationChange(Uuid TenantId, Uuid ApplicationId,
    long ExpectedApplicationRevision, string ChangeKind, string? Name = null,
    string? Purpose = null, string? OwnerReference = null, string? Classification = null,
    Uuid? SystemOwnerPersonId = null, Uuid? AccessOwnerPersonId = null,
    string? ApplicationKind = null, string? Criticality = null)
    : IRequest<ApplicationChangePreview>, IRestrictedApplicationResourceReadRequest,
        IProgramManagementRequest, ICallable
{
    [JsonIgnore]
    public ApplicationRevisionField ClassificationIntent { get; init; }
    [JsonIgnore]
    public ApplicationRevisionField SystemOwnerIntent { get; init; }
    [JsonIgnore]
    public ApplicationRevisionField AccessOwnerIntent { get; init; }
}
