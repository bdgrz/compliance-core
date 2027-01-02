using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Criteria.Queries;
using Badger.Hosting.NativeResponses;
using Cntryl.Portia;

namespace Badger.Features.Criteria;

/// <summary>Maps platform-operator criteria authoring and exact operation receipt routes.</summary>
/// <remarks>
/// Pending receipts remain live reads while independently retried participant decisions settle;
/// they are not frozen as native first responses. The marker satisfies the startup check that covers every
/// mutation; without a native result adapter it leaves these receipts unchanged.
/// </remarks>
public static class CriteriaAuthoringEndpoints
{
    /// <summary>Maps the authoring endpoints.</summary>
    public static IEndpointRouteBuilder MapCriteriaAuthoringEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        endpoints.MapPortiaPut<DraftCriteriaEdition, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-drafts/{operation_id}").WithNativeFirstResponse<DraftCriteriaEdition>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<ChooseInitialEditionLabel, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-initial-labels/{operation_id}").WithNativeFirstResponse<ChooseInitialEditionLabel>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<CancelCriteriaEditionDraftRequest, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-draft-cancellations/{operation_id}").WithNativeFirstResponse<CancelCriteriaEditionDraftRequest>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<BeginCriteriaEditionRename, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-renames/{operation_id}").WithNativeFirstResponse<BeginCriteriaEditionRename>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<CancelCriteriaEditionRename, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-rename-cancellations/{operation_id}").WithNativeFirstResponse<CancelCriteriaEditionRename>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<AbandonCriteriaEditionDraft, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-abandonments/{operation_id}").WithNativeFirstResponse<AbandonCriteriaEditionDraft>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<BeginCriteriaPublication, CriteriaOperationReceipt>(
                "/v1/system/criteria-publication-attempts/{attempt_id}").WithNativeFirstResponse<BeginCriteriaPublication>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<ProposeCriterionChange, CriteriaOperationReceipt>(
                "/v1/system/criteria-changes/{operation_id}").WithNativeFirstResponse<ProposeCriterionChange>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<CorrectCriterionSummary, CriteriaOperationReceipt>(
                "/v1/system/criteria-summary-corrections/{operation_id}").WithNativeFirstResponse<CorrectCriterionSummary>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<SetCriteriaEditionField, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-field-changes/{operation_id}").WithNativeFirstResponse<SetCriteriaEditionField>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaPut<SetCriteriaEditionDisclosure, CriteriaOperationReceipt>(
                "/v1/system/criteria-edition-disclosure-changes/{operation_id}").WithNativeFirstResponse<SetCriteriaEditionDisclosure>()
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");

        endpoints.MapPortiaGet<GetCriteriaEditionDraft, CriteriaEditionDraftView>(
                "/v1/system/criteria-editions/{edition_id}/draft")
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaGet<GetCriteriaOperation, CriteriaOperationReceipt>(
                "/v1/system/criteria-operations/{operation_id}")
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        endpoints.MapPortiaGet<GetCriteriaEditionValueOperation, CriteriaOperationReceipt>(
                "/v1/system/criteria-value-operations/{operation_id}")
            .RequireAuthorization(ComplianceAuthorizationPolicies.ApiUser).WithTags("Criteria authoring");
        return endpoints;
    }
}
