using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.Retention.Commands;

[Discriminator("bdgrz.artifact_retention.basis.record", 1)]
public sealed record RecordArtifactRetentionBasis(Uuid CommandId, Uuid TenantId, string SourceKind, Uuid SourceId,
    string ExpectedContentSha256, long ExpectedRevision, string Reason, DateOnly? PeriodStart = null, DateOnly? PeriodEnd = null)
    : IRequest, IArtifactRetentionAdminRequest, IClientManagementMutationRequest, ICallable;
