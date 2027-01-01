using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Programs.Contracts;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Commands;

/// <summary>Links an exact artifact to the program record and period it supports.</summary>
[Discriminator("bdgrz.evidence.support.link", 1)]
public sealed record LinkEvidenceSupport(Uuid CommandId, Uuid TenantId, Uuid ProgramId, Uuid ArtifactId,
    string SupportedRecordType, Uuid SupportedRecordId, long SupportedRecordRevision,
    DateOnly PeriodStart, DateOnly PeriodEnd, string Purpose, string SufficiencyRationale, long ExpectedRevision)
    : IRequest<EvidenceSupportView>, IProgramScopedRequest, IClientManagementMutationRequest,
        ICallable;
