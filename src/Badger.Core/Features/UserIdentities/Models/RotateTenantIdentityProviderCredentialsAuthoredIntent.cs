using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Policies.Handlers;
namespace Badger.Features.UserIdentities.Models;

/// <summary>
///     The authored fields of a credential rotation that its intent digest covers. The secret-store pointer is
///     represented by the digest of its protected content, never by the pointer.
/// </summary>
public sealed record RotateTenantIdentityProviderCredentialsAuthoredIntent(Uuid TenantId, Uuid ProviderConnectionId,
    string CredentialSha256, string RotationReference, long ExpectedRevision);
