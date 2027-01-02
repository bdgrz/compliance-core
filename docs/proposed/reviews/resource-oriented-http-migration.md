# Resource-oriented HTTP migration

Tracks the move of the mapped API to [ADR 0011](../../architecture/decisions/0011-resource-oriented-http-over-command-query.md).
Each slice is a breaking contract change: clients must move to the new path, and any identifier listed under
"Moved to body" is now a required JSON body property instead of a path segment. MCP tools are unaffected.

`ResourceOrientedRouteTests` checks every mapped route for action names and lists the routes still to be migrated.

## Slice 1: action names in PUT paths (2027-01-02)

| Request | Old path | New path | Moved to body |
| --- | --- | --- | --- |
| `RecordAccessPopulationFacts` | `/v1/access-populations/record-access-population-facts/{command_id}` | `/v1/access-population-facts/{command_id}` | None |
| `MarkAdvisorHandoffReadyForReview` | `/v1/advisor-handoffs/{handoff_id}/ready-for-review/{command_id}` | `/v1/advisor-handoff-review-requests/{command_id}` | `handoff_id` |
| `RecordSampleSelection` | `/v1/auditor-requests/{auditor_request_id}/sample-selections/record-sample-selection/{selection_id}` | `/v1/sample-selections/{selection_id}` | `auditor_request_id` |
| `AmendSampleSelection` | `/v1/auditor-requests/{auditor_request_id}/sample-selections/amend-sample-selection/{selection_id}` | `/v1/sample-selection-amendments/{selection_id}` | `auditor_request_id` |
| `RecordAuditorRequest` | `/v1/auditor-requests/{request_id}/record-auditor-request` | `/v1/auditor-requests/{request_id}` | None |
| `AssignAuditorRequest` | `/v1/auditor-requests/{request_id}/assign-auditor-request/{command_id}` | `/v1/auditor-request-assignments/{command_id}` | `request_id` |
| `ReopenAuditorRequest` | `/v1/auditor-requests/{request_id}/reopen-auditor-request/{command_id}` | `/v1/auditor-request-reopenings/{command_id}` | `request_id` |
| `ResolveAuditorRequest` | `/v1/auditor-requests/{request_id}/resolve-auditor-request/{command_id}` | `/v1/auditor-request-resolutions/{command_id}` | `request_id` |
| `ReviseAuditorRequest` | `/v1/auditor-requests/{request_id}/revise-auditor-request/{command_id}` | `/v1/auditor-request-revisions/{command_id}` | `request_id` |
| `DeliverAuditResponse` | `/v1/auditor-requests/{request_id}/responses/{response_id}/deliver-audit-response/{command_id}` | `/v1/audit-response-deliveries/{command_id}` | `request_id`, `response_id` |
| `RecordAuditorResponseDisposition` | `/v1/auditor-requests/{request_id}/responses/{response_id}/record-auditor-response-disposition/{command_id}` | `/v1/audit-response-dispositions/{command_id}` | `request_id`, `response_id` |
| `ReviewAuditResponse` | `/v1/auditor-requests/{request_id}/responses/{response_id}/review-audit-response/{command_id}` | `/v1/audit-response-reviews/{command_id}` | `request_id`, `response_id` |
| `SubmitAuditResponse` | `/v1/auditor-requests/{request_id}/responses/{response_id}/submit-audit-response/{command_id}` | `/v1/audit-response-submissions/{command_id}` | `request_id`, `response_id` |
| `EvaluateClientIndependence` | `/v1/client-independence-evaluations/evaluate-client-independence/{evaluation_id}` | `/v1/client-independence-evaluations/{evaluation_id}` | None |
| `SetCriteriaTextOverlay` | `/v1/criteria-editions/{edition_id}/overlays/set-criteria-text-overlay/{command_id}` | `/v1/criteria-text-overlays/{command_id}` | `edition_id` |
| `DisableTenantIdentityProvider` | `/v1/identity-providers/{provider_connection_id}/disable/{command_id}` | `/v1/identity-provider-disablements/{command_id}` | `provider_connection_id` |
| `ConfigureTenantIdentityProvider` | `/v1/identity-providers/{provider_connection_id}/{command_id}` | `/v1/identity-provider-configurations/{command_id}` | `provider_connection_id` |
| `ReviseLocation` | `/v1/locations/revise-location/{command_id}` | `/v1/location-revisions/{command_id}` | None |
| `RecordNonattestService` | `/v1/nonattest-services/record-nonattest-service/{service_record_id}` | `/v1/nonattest-services/{service_record_id}` | None |
| `ReviseOperationalProcess` | `/v1/operational-processes/revise-operational-process/{command_id}` | `/v1/operational-process-revisions/{command_id}` | None |
| `ReviseProvider` | `/v1/providers/revise-provider/{command_id}` | `/v1/provider-revisions/{command_id}` | None |
| `ReviseAssuranceReport` | `/v1/providers/{provider_id}/assurance-reports/revise-assurance-report/{command_id}` | `/v1/assurance-report-revisions/{command_id}` | `provider_id` |
| `CloseProviderCoverageGap` | `/v1/providers/{provider_id}/coverage-gaps/close-provider-coverage-gap/{command_id}` | `/v1/provider-coverage-gap-closures/{command_id}` | `provider_id` |
| `LinkProviderCoverageGapRiskAcceptance` | `/v1/providers/{provider_id}/coverage-gaps/{gap_id}/risk-acceptances/link-provider-coverage-gap-risk-acceptance/{command_id}` | `/v1/provider-coverage-gap-risk-acceptances/{command_id}` | `gap_id`, `provider_id` |
| `PlanReadinessGap` | `/v1/readiness/gaps/{gap_id}/plan-readiness-gap/{command_id}` | `/v1/readiness-gap-plans/{command_id}` | `gap_id` |
| `AssignRiskOwner` | `/v1/risks/{risk_id}/assign-risk-owner/{command_id}` | `/v1/risk-owner-assignments/{command_id}` | `risk_id` |
| `ReviseRiskTreatmentAction` | `/v1/risks/{risk_id}/treatment-actions/revise-risk-treatment-action/{command_id}` | `/v1/risk-treatment-action-revisions/{command_id}` | `risk_id` |
| `CreateServiceEngagement` | `/v1/service-engagements/{engagement_id}/create-service-engagement` | `/v1/service-engagements/{engagement_id}` | None |
| `AmendServiceEngagement` | `/v1/service-engagements/{engagement_id}/amend-service-engagement/{command_id}` | `/v1/service-engagement-amendments/{command_id}` | `engagement_id` |
| `ProposeServiceEngagementStaff` | `/v1/service-engagements/{engagement_id}/propose-service-engagement-staff/{command_id}` | `/v1/service-engagement-staff-proposals/{command_id}` | `engagement_id` |
| `ApproveSystemDescription` | `/v1/system-descriptions/{description_id}/approve-system-description/{command_id}` | `/v1/system-description-approvals/{command_id}` | `description_id` |
| `CreateSystemDescriptionDraft` | `/v1/system-descriptions/{description_id}/create-system-description-draft` | `/v1/system-descriptions/{description_id}` | None |
| `ProposeSystemDescriptionSuccessor` | `/v1/system-descriptions/{description_id}/propose-system-description-successor/{command_id}` | `/v1/system-description-successors/{command_id}` | `description_id` |
| `RecordSystemDescriptionNoChangeDecision` | `/v1/system-descriptions/{description_id}/record-system-description-no-change-decision/{command_id}` | `/v1/system-description-no-change-decisions/{command_id}` | `description_id` |
| `ReviewSystemDescription` | `/v1/system-descriptions/{description_id}/review-system-description/{command_id}` | `/v1/system-description-reviews/{command_id}` | `description_id` |
| `ReviseSystemDescriptionDraft` | `/v1/system-descriptions/{description_id}/revise-system-description-draft/{command_id}` | `/v1/system-description-revisions/{command_id}` | `description_id` |
| `RegisterFirmStaff` | `/v1/system/firm-staff/{staff_member_id}/register-firm-staff` | `/v1/system/firm-staff/{staff_member_id}` | None |
| `SetFirmStaffStatus` | `/v1/system/firm-staff/{staff_member_id}/set-firm-staff-status/{command_id}` | `/v1/system/firm-staff-status-changes/{command_id}` | `staff_member_id` |
| `ReviseTrainingRequirement` | `/v1/training-requirements/revise-training-requirement/{command_id}` | `/v1/training-requirement-revisions/{command_id}` | None |
| `AbandonCriteriaEditionDraft` | `/v1/system/criteria-editions/{edition_id}/abandon-operations/{operation_id}` | `/v1/system/criteria-edition-abandonments/{operation_id}` | `edition_id` |

## Remaining

- POST routes, including the action routes for service identities, waivers and work relationships.
- `command_id` segments that are only retry tokens, and nesting deeper than one subordinate level.
- Response bodies on writes.
- Status links in `202` responses and work items still use retired `/api/v1/...` paths, and no operation-status
  resource is mapped. Issue #1055 covers that resource.
