using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
namespace Badger.Features.Commitments.Services;

/// <summary>Creation compares the normalized identity and authored terms that the existing commitment business contract preserves.</summary>
static class CommitmentCreateIntent
{
    public static string Digest(CreateCommitmentDraft request) => AuthoredIntentDigest.Compute(request with
    {
        Kind = CommitmentDraft.NormalizeKind(request.Kind),
        Identifier = CommitmentDraft.NormalizeIdentifier(request.Identifier),
        Statement = request.Statement?.Trim()!,
        Context = request.Context?.Trim()!,
        SourceReference = request.SourceReference?.Trim()!,
    });
}
