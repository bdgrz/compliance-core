using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Events;
using Badger.Features.Evidence.Rules;

namespace Badger.Features.Evidence.Aggregates;

/// <summary>
///     Owns the one attributed receipt for one artifact download request. Downloads live here, not on the artifact,
///     so reading evidence never changes the revision that reviews, disclosures and redactions pin.
/// </summary>
public sealed class ArtifactDownloadGrant : Aggregate
{
    public const string Area = "artifact-download-grants";

    readonly Uuid _tenantId;
    readonly Uuid _artifactId;
    readonly Uuid _requestId;

    public ArtifactDownloadGrant(Uuid tenantId, Uuid artifactId, Uuid requestId)
        : base(IdentityOf(tenantId, artifactId, requestId),
            new EventStreamAddress(tenantId.ToString(), Area, IdentityOf(tenantId, artifactId, requestId).ToString()))
    {
        if (tenantId == Uuid.Empty || artifactId == Uuid.Empty || requestId == Uuid.Empty)
            throw new ArgumentException("A download grant requires tenant, artifact, and request identities.");
        _tenantId = tenantId;
        _artifactId = artifactId;
        _requestId = requestId;
        On<EvidenceArtifactDownloadIssued>(fact => Issued = fact);
    }

    public static Uuid IdentityOf(Uuid tenantId, Uuid artifactId, Uuid requestId) =>
        Uuid.CreateVersion5(artifactId,
            $"artifact-download-grant:v1:{tenantId}:{requestId}");

    public EvidenceArtifactDownloadIssued? Issued { get; private set; }

    /// <summary>Records who received which artifact content, and why. A repeat of the same request adds nothing.</summary>
    public Result Issue(long artifactRevision, string contentSha256, long contentLength, string purpose,
        ActorReference issuedBy, DateTimeOffset issuedAt)
    {
        purpose = purpose?.Trim() ?? string.Empty;
        if (Issued is { } prior)
            return prior.ContentSha256 == contentSha256 && prior.ContentLength == contentLength &&
                   prior.Purpose == purpose && prior.IssuedBy.Kind == issuedBy?.Kind &&
                   prior.IssuedBy.Id == issuedBy?.Id
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The download request was already issued with another purpose, content or member."));
        if (artifactRevision <= 0 || contentLength <= 0 || contentSha256 is not { Length: 64 } ||
            purpose.Length is 0 or > EvidenceRules.MaximumTextLength ||
            issuedBy is not { Kind: "member", Display.Length: > 0 and <= 200 } ||
            !Uuid.TryParse(issuedBy.Id, out var memberId) || memberId == Uuid.Empty || issuedAt == default)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A download must identify the artifact content, purpose, and member actor."));
        RaiseEvent(new EvidenceArtifactDownloadIssued(_tenantId, _artifactId, artifactRevision, _requestId,
            contentSha256, contentLength, purpose, issuedBy, issuedAt));
        return Result.Success;
    }
}
