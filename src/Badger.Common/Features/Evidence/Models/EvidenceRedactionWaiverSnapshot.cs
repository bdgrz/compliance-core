using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.Evidence.Models;

/// <summary>Exact bounded SoD exception provenance, without the administrative rationale.</summary>
public sealed record EvidenceRedactionWaiverSnapshot(Uuid TenantId, Uuid WaiverId,
    SeparationOfDutiesWaiverScope Scope, Uuid BeneficiaryMemberId, Uuid RequesterMemberId,
    Uuid ApproverMemberId, DateTimeOffset RequestedAt, DateTimeOffset ApprovedAt,
    DateTimeOffset ExpiresAt);
