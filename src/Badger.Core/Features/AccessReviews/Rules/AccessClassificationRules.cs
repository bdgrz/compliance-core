using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Rules;

/// <summary>
///     The identity-shape rules of an explicit classification (M0-D07). Human requires a person, NHI a governed
///     service identity, and shared an accountable owner and justification.
/// </summary>
static class AccessClassificationRules
{
    public static RequestError? Validate(string classification, string rationale, Uuid? personId,
        Uuid? serviceIdentityId, Uuid? ownerPersonId, string? justification)
    {
        if (!AccessReviewVocabulary.Classifications.Contains(classification ?? string.Empty))
            return new(RequestErrorKind.Validation,
                "The classification must be human, nhi, shared, or unclassified.");
        if (!AccessReviewVocabulary.IsBoundedText(rationale, 2000))
            return new(RequestErrorKind.Validation,
                "A classification requires a rationale of at most 2000 characters.");
        var valid = classification switch
        {
            AccessReviewVocabulary.Human => personId is not null && serviceIdentityId is null &&
                                            ownerPersonId is null && justification is null,
            AccessReviewVocabulary.Nhi => serviceIdentityId is not null && personId is null &&
                                          ownerPersonId is null && justification is null,
            AccessReviewVocabulary.Shared => ownerPersonId is not null && personId is null &&
                                             serviceIdentityId is null &&
                                             AccessReviewVocabulary.IsBoundedText(justification, 2000),
            _ => personId is null && serviceIdentityId is null && ownerPersonId is null &&
                 justification is null,
        };
        return valid
            ? null
            : new RequestError(RequestErrorKind.Validation,
                "Human requires only a person, nhi only a service identity, shared an accountable owner and justification, and unclassified none.");
    }
}
