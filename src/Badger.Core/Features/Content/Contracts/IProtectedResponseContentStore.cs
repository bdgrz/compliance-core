using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Content.Contracts;

/// <summary>Persistent, scoped, authenticated encryption of confidential original responses.</summary>
public interface IProtectedResponseContentStore
{
    /// <summary>Fails closed when no configured active persistent encryption key is available.</summary>
    void RequireConfigured();

    /// <summary>Publishes a fresh encrypted candidate and verifies it before returning its opaque reference.</summary>
    Task<ProtectedResponseContentRef> WriteVerifiedAsync(ProtectedResponseScope scope, string schema,
        ReadOnlyMemory<byte> plaintext, CancellationToken ct = default);

    /// <summary>Authenticates the exact scope, schema, envelope and configured key before returning plaintext.</summary>
    Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(ProtectedResponseScope scope, ProtectedResponseContentRef reference,
        CancellationToken ct = default);
}
