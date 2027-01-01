using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>An approved, expiring exception to one expectation for one principal and optional entitlement.</summary>
public sealed record AccessExpectationExceptionView(Uuid ExceptionId, Uuid ExpectationId,
    string ProviderSubjectId, string? ProviderEntitlementId, string Rationale,
    DateTimeOffset ExpiresAt, ActorReference ApprovedBy, DateTimeOffset ApprovedAt);
