using Badger.Features.AccessControl.Services;
using Badger.Features.Criteria.Aggregates;
using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Events;
using Badger.Features.Criteria.Rules;
using Badger.Features.Kernel.Services;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Services;

static class CriteriaEntryDecisionSourceRules
{
    internal static bool ValidAbandonment(CriteriaEditionDraftAbandoned value)
    {
        if (value.EditionId == Uuid.Empty || value.DraftGeneration == Uuid.Empty || value.OperationId == Uuid.Empty ||
            value.ExecutionGeneration <= 0 || !EditionLabelClaim.TryNormalize(value.Label, out var label) ||
            label != value.Label || value.LabelGeneration <= 0 || value.Admission is null ||
            !CriteriaContentBounds.AdmissionFields(value.Actor, value.Admission))
            return false;
        var digest = AuthoredIntentDigest.Compute(new AbandonCriteriaEditionDraft(value.EditionId, value.OperationId));
        return AccessAdmissionEvidenceBinding.BindsCriteriaOperator(value.Admission, value.Admission.UserId,
            value.Actor, value.OperationId, new CriteriaEdition(value.EditionId).Stream.ToString(),
            CriteriaEdition.BindAdmissionDigest(digest, value.ExecutionGeneration));
    }
}
