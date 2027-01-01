using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Tenants.Services;

/// <summary>Configuration used once to seed the event-sourced operator roster.</summary>
public sealed class PlatformOperatorAuthority
{
    readonly Uuid[] _userIds;

    public PlatformOperatorAuthority(IEnumerable<Uuid> userIds, bool developerAuthentication = false)
    {
        _userIds = [.. userIds.Distinct()];
        DeveloperAuthentication = developerAuthentication;
    }

    public bool DeveloperAuthentication { get; }
    public IReadOnlyList<Uuid> BootstrapUserIds => _userIds;

    public static PlatformOperatorAuthority FromConfiguration(IConfiguration configuration,
        bool developerAuthentication)
    {
        var userIds = new List<Uuid>();
        foreach (var value in configuration.GetSection("PlatformOperators:UserIds").GetChildren())
        {
            if (!Uuid.TryParse(value.Value, CultureInfo.InvariantCulture, out var userId) || userId == Uuid.Empty)
                throw new InvalidOperationException("PlatformOperators:UserIds must contain nonempty UUIDs.");
            userIds.Add(userId);
        }

        return new PlatformOperatorAuthority(userIds, developerAuthentication);
    }
}
