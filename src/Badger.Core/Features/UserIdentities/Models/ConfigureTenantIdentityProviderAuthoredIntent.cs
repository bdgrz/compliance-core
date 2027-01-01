using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Policies.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.UserIdentities.Models;

/// <summary>
///     The authored fields of a connection configuration that its intent digest covers. The secret-store pointer is
///     represented by the digest of its protected content, never by the pointer, and the audiences are in their
///     normalized order so an equivalent retry compares equal.
/// </summary>
public sealed record ConfigureTenantIdentityProviderAuthoredIntent(Uuid TenantId, Uuid ProviderConnectionId,
    string Issuer, string ClientId, IReadOnlyList<string> AllowedAudiences, string CredentialSha256,
    long ExpectedRevision);
