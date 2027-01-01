using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The practice subject pair of the generic acquire receiver: it reserves one staff member or canonical user
///     temporarily and exclusively for the frozen practice. The reservation derives from the original root admission
///     and does not wait for any other grant. A subject that permanently serves the opposite practice rejects the
///     operation and fences the key through the abort path; another operation holding the opposite practice only
///     makes the reservation wait.
/// </summary>
sealed class ReservePracticeIndependenceHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementAcceptanceVerifier verifier)
    : AuthorizeSourceUseHandler<PracticeIndependenceCommitment, ReservePracticeIndependence>(reader, executor,
        content, clock)
{
    protected override PracticeIndependenceCommitment Open(ReservePracticeIndependence request,
        Uuid selectedCommandId) =>
        new(EngagementPersonalDecisionVerifier.TenantOf(request.Target), request.SubjectKind, request.SubjectId,
            selectedCommandId, request.Practice, EngagementOf(request.Source));

    protected override async ValueTask<Result<SourceUseSource>> VerifyAsync(ReservePracticeIndependence request,
        CancellationToken ct)
    {
        var verified = await verifier.AuthorizeAsync(request.Source, request.Intent, request.OperationId,
            Uuid.Empty, request.CommandId, request.Target, request.Generation, nameof(ReservePracticeIndependence),
            PinnedUse.None, ct).ConfigureAwait(false);
        if (!verified.IsSuccess || verified.Value!.SupersededReason is not null)
            return verified;
        try
        {
            var subject = await Content.ReadJsonAsync<PracticeSubjectIntent>(request.Target.Realm,
                verified.Value.Requirement.RequiredFacts, ct).ConfigureAwait(false);
            if (subject.Kind != request.SubjectKind || subject.SubjectId != request.SubjectId ||
                subject.Practice != request.Practice || subject.Stream != request.Target)
                return Result<SourceUseSource>.Failure(EngagementAcceptanceVerifier.Permanent(
                    "The reservation differs from the frozen practice subject."));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<SourceUseSource>.Failure(EngagementAcceptanceVerifier.Permanent(
                $"The frozen practice subject cannot be verified: {exception.Message}"));
        }

        return verified;
    }

    protected override ValueTask<Result> VerifyPinnedAsync(PracticeIndependenceCommitment owner,
        SourceUseRequirement requirement, CancellationToken ct) =>
        ValueTask.FromResult(IsPinned(owner, requirement)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The subject permanently serves the opposite practice for this client.", false)));

    protected override bool IsPinned(PracticeIndependenceCommitment owner, SourceUseRequirement requirement) =>
        owner.Practice is null || owner.Practice == owner.IntendedPractice;

    protected override Func<PracticeIndependenceCommitment, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (PracticeIndependenceCommitment owner, OperationProvenance provenance, ImmutableContentRef intent,
            long generation) => owner.Reserve(provenance, intent, generation);

    protected override ValueTask<Result<ReceiverOutcome>> RefuseAsync(ReservePracticeIndependence request,
        SourceUseSource source, string reason, IExecutionContext context, CancellationToken ct) =>
        ValueTask.FromResult(Result<ReceiverOutcome>.Success(new ReceiverOutcome.Rejected(reason, null)));

    static Uuid EngagementOf(NativeFactReference source) =>
        Uuid.TryParse(source.Stream.Resource, CultureInfo.InvariantCulture, out var engagementId)
            ? engagementId
            : Uuid.Empty;
}
