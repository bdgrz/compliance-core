using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>An approved exception that lets the campaign complete without verified remediation.</summary>
public sealed record AccessRemediationExceptionView(Uuid ExceptionId, string Rationale,
    DateTimeOffset? ExpiresAt, ActorReference ApprovedBy, DateTimeOffset ApprovedAt);
