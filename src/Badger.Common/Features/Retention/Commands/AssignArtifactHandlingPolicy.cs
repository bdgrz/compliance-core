using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.Retention.Commands;

/// <summary>Records the assign artifact handling policy intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.retention.assign-artifact-handling-policy", 1)]
public sealed record AssignArtifactHandlingPolicy(Uuid TenantId, Uuid ArtifactId, long ExpectedRevision, string HandlingClass, long PolicyVersion, string Rationale) : IRequest, IArtifactRetentionAdminRequest, IClientManagementMutationRequest, ICallable;
