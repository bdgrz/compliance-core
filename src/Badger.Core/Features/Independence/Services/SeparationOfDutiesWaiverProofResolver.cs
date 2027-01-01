using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Contracts;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
namespace Badger.Features.Independence.Services;

/// <summary>
/// Resolves waiver proofs by hydrating the waiver aggregate and re-reading its approval event through the source
/// fact resolver. The waiver stream holds the recorded event at position 0 and, once approved, the approval at
/// position 1; no other event exists, so the approval locator is never searched for.
/// </summary>
public sealed class SeparationOfDutiesWaiverProofResolver(IAggregateReader reader, ISourceFactResolver facts)
    : ISeparationOfDutiesWaiverProofResolver
{
    const ulong ApprovalPosition = 1;

    /// <inheritdoc />
    public async ValueTask<Result<SeparationOfDutiesWaiverProof>> ResolveAsync(
        SeparationOfDutiesWaiverProofScope scope, DateTimeOffset at, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (!IsWellFormed(scope))
            return Result<SeparationOfDutiesWaiverProof>.Failure(Invalid());
        var proof = await BuildAsync(scope, ct).ConfigureAwait(false);
        if (proof is null || !Authorizes(proof, scope, at))
            return Result<SeparationOfDutiesWaiverProof>.Failure(Denied());
        return Result<SeparationOfDutiesWaiverProof>.Success(proof);
    }

    /// <inheritdoc />
    public async ValueTask<Result> VerifyAsync(SeparationOfDutiesWaiverProof proof, DateTimeOffset at,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(proof);
        var scope = proof.ToScope();
        if (!IsWellFormed(scope))
            return Result.Failure(Invalid());
        var stored = await BuildAsync(scope, ct).ConfigureAwait(false);
        if (stored is null || !Authorizes(stored, scope, at) ||
            !StringComparer.Ordinal.Equals(ContentDigest.OfJson(stored), ContentDigest.OfJson(proof)))
            return Result.Failure(Denied());
        return Result.Success;
    }

    static bool Authorizes(SeparationOfDutiesWaiverProof proof, SeparationOfDutiesWaiverProofScope scope,
        DateTimeOffset at) => proof.ToScope() == scope && at >= proof.ValidFrom && at < proof.ValidUntil;

    async ValueTask<SeparationOfDutiesWaiverProof?> BuildAsync(SeparationOfDutiesWaiverProofScope scope,
        CancellationToken ct)
    {
        var waiver = await reader.HydrateAsync(new SeparationOfDutiesWaiver(scope.TenantId, scope.WaiverId), ct)
            .ConfigureAwait(false);
        if (!waiver.IsRecorded || waiver.ApprovedAt is not { } approvedAt ||
            waiver.ApproverMemberId is not { } approver || waiver.Scope is not { } recorded)
            return null;
        ResolvedSourceFact fact;
        try
        {
            fact = await facts.ResolveAsync(waiver.Stream, ApprovalPosition, ct).ConfigureAwait(false);
        }
        catch (SourceFactVerificationException)
        {
            return null;
        }

        if (fact.Event is not SeparationOfDutiesWaiverApproved approval ||
            EventKind.Of(approval) != EventKind.Of(typeof(SeparationOfDutiesWaiverApproved)) ||
            approval.TenantId != scope.TenantId || approval.WaiverId != scope.WaiverId ||
            approval.ApproverMemberId != approver || approval.ApprovedAt != approvedAt ||
            fact.Locator.Source != waiver.Stream)
            return null;
        return new SeparationOfDutiesWaiverProof(waiver.TenantId, waiver.Id, waiver.BeneficiaryMemberId,
            waiver.BeneficiaryMemberId, recorded.Action, recorded.RecordType, recorded.RecordId,
            recorded.VersionId, recorded.Revision, fact.Locator, approvedAt, waiver.ExpiresAt);
    }

    static bool IsWellFormed(SeparationOfDutiesWaiverProofScope scope) =>
        scope.TenantId != Uuid.Empty && scope.WaiverId != Uuid.Empty && scope.SubjectId != Uuid.Empty &&
        scope.ActorId != Uuid.Empty && scope.TargetId != Uuid.Empty && scope.TargetVersionId != Uuid.Empty &&
        scope.TargetRevision > 0 && !string.IsNullOrWhiteSpace(scope.Action) &&
        !string.IsNullOrWhiteSpace(scope.TargetType);

    static RequestError Invalid() => new(RequestErrorKind.Validation,
        "A separation-of-duties waiver proof requires a complete exact scope.");

    static RequestError Denied() => new(RequestErrorKind.Forbidden,
        "No approved separation-of-duties waiver authorizes this exact scope.");
}
