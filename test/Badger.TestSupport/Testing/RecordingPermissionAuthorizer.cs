using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Authorizers;
namespace Badger.Tests.Testing;

/// <summary>Answers every permission check the same way and records the permissions asked for.</summary>
sealed class RecordingPermissionAuthorizer(bool allowed) : IPermissionAuthorizer
{
    public List<string> Permissions { get; } = [];

    public List<Uuid> MemberIds { get; } = [];

    public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
        string permission, CancellationToken ct = default)
    {
        Permissions.Add(permission);
        MemberIds.Add(memberId);
        return ValueTask.FromResult(allowed);
    }
}
