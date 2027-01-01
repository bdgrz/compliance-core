using System.Collections.Concurrent;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Services;

/// <summary>Temporary in-process delivery for development and automated verification.</summary>
public sealed class MockTenantInvitationDelivery : ITenantInvitationDelivery
{
    readonly ConcurrentDictionary<(Uuid TenantId, string EmailAddress), string> _messages = new();

    public ValueTask SendAsync(Uuid attemptId, Uuid tenantId, string emailAddress, string token,
        CancellationToken ct)
    {
        _ = attemptId;
        ct.ThrowIfCancellationRequested();
        _messages[(tenantId, emailAddress)] = token;
        return ValueTask.CompletedTask;
    }

    public bool TryGetLatest(Uuid tenantId, string emailAddress, out string? token) =>
        _messages.TryGetValue((tenantId, emailAddress), out token);
}
