using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.Retention.Commands;

/// <summary>Records the place artifact engagement hold intent required by the owning feature workflow.</summary>
[Discriminator("bdgrz.retention.place-artifact-engagement-hold", 1)]
public sealed record PlaceArtifactEngagementHold(Uuid TenantId, Uuid HoldId, Uuid EngagementId, Uuid? ReportArtifactId, string Scope, string Authority, string Reason) : IRequest, IArtifactRetentionAdminRequest, IClientManagementMutationRequest, ICallable;
