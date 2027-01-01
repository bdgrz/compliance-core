using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Work.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessReviews.Services;

/// <summary>
///     Provider hints that only propose a classification: a non-human principal kind proposes
///     <c>nhi</c>, and a user account whose email matches exactly one roster person proposes
///     <c>human</c>. A match to several people is an ambiguous correlation and proposes nothing.
/// </summary>
public static class AccessPrincipalProposals
{
    public static (AccessPrincipalProposalView? Proposal, bool Ambiguous) Propose(
        AccessPrincipalFact principal, IReadOnlyList<PersonView> people)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(people);
        if (AccessReviewVocabulary.NonHumanKinds.Contains(principal.PrincipalKind))
            return (new AccessPrincipalProposalView(AccessReviewVocabulary.Nhi, null,
                $"The provider principal kind {principal.PrincipalKind} is non-human."), false);
        if (principal.PrincipalKind != AccessReviewVocabulary.UserAccount ||
            string.IsNullOrWhiteSpace(principal.Email))
            return (null, false);
        var matches = people.Where(person => string.Equals(person.WorkEmail?.Trim(),
            principal.Email.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        return matches.Length switch
        {
            1 => (new AccessPrincipalProposalView(AccessReviewVocabulary.Human, matches[0].PersonId,
                "The account email matches one roster person's work email."), false),
            > 1 => (null, true),
            _ => (null, false),
        };
    }
}
