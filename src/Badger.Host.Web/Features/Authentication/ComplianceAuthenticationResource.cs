using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Handlers;
namespace Badger.Features.Authentication;

/// <summary>A trusted resource-server token issuer and audience pair.</summary>
public sealed record ComplianceAuthenticationResource(
    string Name,
    string Authority,
    string Audience,
    bool RequireHttpsMetadata);
