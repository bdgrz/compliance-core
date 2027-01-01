using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.UserIdentities.Models;

/// <summary>
///     A validated, normalized OIDC connection definition. <paramref name="CredentialReference" /> is the secret-store
///     pointer; it is handled only to be frozen as protected content and to be compared by digest.
/// </summary>
public sealed record TenantIdentityProviderConfiguration(string Issuer, string ClientId,
    IReadOnlyList<string> AllowedAudiences, string CredentialReference);
