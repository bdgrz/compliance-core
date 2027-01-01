using Cntryl.Portia;
using Badger.Features.Incidents.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Incidents.Events;

/// <summary>One bounded native incident fact with exact immutable business payload and original accepted response.</summary>
[Discriminator("bdgrz.incidents.compliance-incident-impact-assessed", 3)]
public sealed record ComplianceIncidentImpactAssessed(Uuid TenantId, Uuid SubjectId, long Revision, Uuid? ActorMemberId,
    ComplianceIncidentAuthorityHeader Header, ImmutableContentRef CurrentContent, ImmutableContentRef Change, long NativeSequence,
    int ChangeCount, OperationProvenance Operation, ImmutableContentRef FirstResponse, ImmutableContentRef OperationResult,
    DateTimeOffset OccurredAt) : DomainEvent, IComplianceIncidentFact;
