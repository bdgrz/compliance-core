using Cntryl.Portia;
using Badger.Features.Retention.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Queries;

/// <summary>Admin-only import consumer of canonical retention authority.</summary>
[Discriminator("bdgrz.application_import.retention.get", 1)]
public sealed record GetApplicationImportRetention(Uuid TenantId, Uuid BatchId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ArtifactRetentionView>, IArtifactRetentionAdminRequest, ICallable;
