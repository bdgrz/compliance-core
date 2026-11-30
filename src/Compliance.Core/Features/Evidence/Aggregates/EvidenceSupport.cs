using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Evidence.Commands;
using Bdgrz.Compliance.Features.Evidence.Events;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Examinations.Aggregates;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.Kernel.Services;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Retention.Commands;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.Versioning.Models;
using Bdgrz.Compliance.Features.Versioning.Rules;
using Cntryl.Portia;
namespace Bdgrz.Compliance.Features.Evidence.Aggregates;

/// <summary>Owns one immutable, period-aware assertion linking an artifact to an exact source revision.</summary>
public sealed class EvidenceSupport : Aggregate
{
    const int MaximumTextLength = 2000;
    static readonly HashSet<string> SupportedTypes =
    [
with(StringComparer.Ordinal),         "control", "control_version", "control_occurrence", "control_evaluation", "period"
    ];

    readonly Uuid _tenantId;
    Uuid _programId;

    public EvidenceSupportLinked? Current { get; private set; }
    public EvidenceSupportWithdrawn? Withdrawal { get; private set; }
    public long Revision => Withdrawal?.Revision ?? Current?.Revision ?? 0;
    public bool IsActive => Current is not null && Withdrawal is null;

    public EvidenceSupport(Uuid tenantId, Uuid programId, Uuid supportId)
        : base(supportId, new EventStreamAddress(tenantId.ToString(), "evidence-support",
            supportId.ToString()))
    {
        _tenantId = tenantId;
        _programId = programId;
        On<EvidenceSupportLinked>(Apply);
        On<EvidenceSupportWithdrawn>(Apply);
    }

    /// <summary>Reads the tenant-owned identity before checking its immutable program binding.</summary>
    public static EvidenceSupport ForVerification(Uuid tenantId, Uuid supportId) =>
        new(tenantId, Uuid.Empty, supportId);

    /// <summary>The authored command identity is the immutable support assertion identity.</summary>
    public static Uuid IdFor(LinkEvidenceSupport request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.CommandId;
    }

    /// <summary>Replays the accepted assertion before selecting mutable artifact or target facts.</summary>
    public Result<EvidenceSupportView>? Replay(LinkEvidenceSupport request, ActorReference actor)
    {
        if (Current is not { } original)
            return null;
        return request.CommandId == Id && request.TenantId == _tenantId && request.ProgramId == _programId &&
               original.OriginalExpectedRevision == request.ExpectedRevision &&
               original.AuthoredIntentSha256 == AuthoredIntentDigest.Compute(request) &&
               actor.Kind == "member" && actor.Id == original.ActorMemberId!.Value.ToString()
            ? Result<EvidenceSupportView>.Success(View()!)
            : Result<EvidenceSupportView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The support identity already accepted another actor or authored intent."));
    }

    /// <summary>The frozen original assertion view, including its original source, actor display and time.</summary>
    public EvidenceSupportView? View() => Current is not { } value ? null : new(value.TenantId, value.ProgramId,
        value.SubjectId, value.ArtifactId, value.ArtifactRevision, value.ArtifactContentSha256!,
        value.SupportedRecordType!, value.SupportedRecordId, value.SupportedRecordRevision,
        value.PeriodStart, value.PeriodEnd, value.Purpose!, value.SufficiencyRationale!,
        value.ActorMemberId!.Value, value.ActorDisplay!, value.OccurredAt);

    public CommandFailure? Link(LinkEvidenceSupport request, long artifactRevision,
        string artifactContentSha256, ActorReference actor, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(actor);
        if (Replay(request, actor) is { } original)
            return original.IsSuccess ? null : CommandFailure.StateConflict(original.Error!.Message!);
        if (request.ExpectedRevision != Revision)
            return CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("evidence support", Revision));
        var recordType = NormalizeType(request.SupportedRecordType);
        var purpose = request.Purpose?.Trim() ?? string.Empty;
        var rationale = request.SufficiencyRationale?.Trim() ?? string.Empty;
        if (_tenantId == Uuid.Empty || _programId == Uuid.Empty || Id == Uuid.Empty ||
            request.TenantId != _tenantId || request.ProgramId != _programId ||
            Id != IdFor(request) || request.ArtifactId == Uuid.Empty ||
            artifactRevision <= 0 || !Sha256(artifactContentSha256) ||
            !SupportedTypes.Contains(recordType) || request.SupportedRecordId == Uuid.Empty ||
            request.SupportedRecordRevision <= 0 || request.PeriodStart == default ||
            request.PeriodEnd == default || request.PeriodStart > request.PeriodEnd ||
            !BoundedText(purpose) || !BoundedText(rationale) ||
            actor is not { Kind: "member", Id.Length: > 0 } ||
            string.IsNullOrWhiteSpace(actor.Display) || actor.Display.Trim().Length > 200 ||
            !Uuid.TryParse(actor.Id, out var actorMemberId) || actorMemberId == Uuid.Empty ||
            occurredAt == default)
            return CommandFailure.InvalidContent(
                "Evidence support requires an exact source revision, valid covered period, and attributed rationale.");

        RaiseEvent(new EvidenceSupportLinked(_tenantId, Id, 1, actorMemberId, occurredAt)
        {
            OriginalExpectedRevision = request.ExpectedRevision,
            AuthoredIntentSha256 = AuthoredIntentDigest.Compute(request),
            ProgramId = _programId,
            ArtifactId = request.ArtifactId,
            ArtifactRevision = artifactRevision,
            ArtifactContentSha256 = artifactContentSha256,
            SupportedRecordType = recordType,
            SupportedRecordId = request.SupportedRecordId,
            SupportedRecordRevision = request.SupportedRecordRevision,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            Purpose = purpose,
            SufficiencyRationale = rationale,
            ActorDisplay = actor.Display.Trim(),
        });
        return null;
    }

    /// <summary>Terminates new reliance while retaining the original link and its accepted receipt.</summary>
    public CommandFailure? Withdraw(WithdrawEvidenceSupport request, ActorReference actor, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(actor);
        if (Current is not { } original)
            return CommandFailure.MissingRecord("The evidence support link was not found.");
        if (Withdrawal is { } prior)
            return request.TenantId == _tenantId && request.ProgramId == _programId && request.SupportId == Id &&
                   request.CommandId == prior.CommandId && request.ExpectedRevision == prior.OriginalExpectedRevision &&
                   AuthoredIntentDigest.Compute(request) == prior.AuthoredIntentSha256 &&
                   actor.Kind == "member" && Uuid.TryParse(actor.Id, out var retryMemberId) &&
                   retryMemberId == prior.ActorMemberId
                ? null
                : CommandFailure.StateConflict("The support withdrawal already accepted another actor or authored intent.");
        if (request.ExpectedRevision != Revision)
            return CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("evidence support", Revision));
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (request.CommandId == Uuid.Empty || request.TenantId != _tenantId || request.ProgramId != _programId ||
            request.SupportId != Id || !BoundedText(reason) || actor.Kind != "member" ||
            !Uuid.TryParse(actor.Id, out var memberId) || memberId == Uuid.Empty ||
            string.IsNullOrWhiteSpace(actor.Display) || actor.Display.Trim().Length > 200 ||
            occurredAt == default || occurredAt < original.OccurredAt)
            return CommandFailure.InvalidContent("Withdrawal requires the exact support scope, a reason, and a member actor.");
        RaiseEvent(new EvidenceSupportWithdrawn(_tenantId, Id, Revision + 1, memberId, occurredAt, _programId,
            request.CommandId, request.ExpectedRevision, AuthoredIntentDigest.Compute(request), reason, actor.Display.Trim()));
        return null;
    }

    void Apply(EvidenceSupportLinked ev)
    {
        var recordType = NormalizeType(ev.SupportedRecordType);

        Current = ev;
        _programId = ev.ProgramId;
    }

    void Apply(EvidenceSupportWithdrawn ev)
    {

        Withdrawal = ev;
    }

    static string NormalizeType(string? value) => value?.Trim().ToLowerInvariant() ?? string.Empty;

    static bool BoundedText(string? value) => !string.IsNullOrWhiteSpace(value) &&
        value.Trim().Length <= MaximumTextLength;

    static bool Sha256(string? value) => value is { Length: 64 } &&
        value.All(static character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
