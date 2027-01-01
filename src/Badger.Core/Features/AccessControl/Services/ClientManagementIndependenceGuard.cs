using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Services;

/// <summary>A denial-only wall over the canonical user's permanent practice commitment for the client.</summary>
public sealed class ClientManagementIndependenceGuard(IAggregateReader reader)
{
    public async ValueTask<bool> CanAuthorAsync(Uuid tenantId, Uuid canonicalUserId, CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || canonicalUserId == Uuid.Empty)
            return false;
        var user = await reader.HydrateAsync(new PracticeIndependenceCommitment(tenantId,
            PracticeSubjectKind.CanonicalUser, canonicalUserId), ct).ConfigureAwait(false);
        return !user.Serves(PracticeIndependenceCommitment.Attest);
    }
}
