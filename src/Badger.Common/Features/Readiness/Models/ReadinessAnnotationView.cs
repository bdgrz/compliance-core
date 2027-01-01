using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.Commands;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Retention.Models;
namespace Badger.Features.Readiness.Models;

/// <summary>
///     Attributed, immutable advisor feedback on one gap of one exact assessment. Current is false
///     once a later assessment supersedes it. Feedback never satisfies a decision or approval.
/// </summary>
public sealed record ReadinessAnnotationView(Uuid AnnotationId, Uuid AssessmentId, Uuid GapId,
    string Body, Uuid AuthorMemberId, ActorReference AuthoredBy, DateTimeOffset AnnotatedAt,
    bool Current = true);
