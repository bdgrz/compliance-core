using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Tenants.Processes;

/// <summary>Durable CAS store for the delivery process state of invitations.</summary>
public interface ITenantInvitationDeliveryStore
{
    /// <summary>Reads the record of one invitation, or null when no delivery began.</summary>
    Task<TenantInvitationDeliveryRecord?> ReadAsync(Uuid tenantId, Uuid invitationId, CancellationToken ct = default);

    /// <summary>Creates the record when absent and returns the stored record either way.</summary>
    Task<TenantInvitationDeliveryRecord> CreateIfAbsentAsync(TenantInvitationDeliveryRecord record,
        CancellationToken ct = default);

    /// <summary>Replaces the record when its stored version equals <paramref name="expectedVersion" />.</summary>
    /// <exception cref="Badger.Features.Processes.Processes.ProcessConcurrencyException">The stored version differs or the record is missing.</exception>
    Task<TenantInvitationDeliveryRecord> ReplaceAsync(TenantInvitationDeliveryRecord record, long expectedVersion,
        CancellationToken ct = default);
}
