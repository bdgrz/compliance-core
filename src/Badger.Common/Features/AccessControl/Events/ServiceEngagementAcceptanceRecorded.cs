using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Events;

/// <summary>
///     The engagement was accepted: every temporary grant was authorized irreversibly and every permanent practice
///     wall was committed before this fact. <paramref name="AcceptanceContent" /> is the complete original
///     <see cref="ServiceEngagementAcceptanceView" />, and <paramref name="Revision" /> is the engagement revision after
///     it. <paramref name="OperationResult" /> is the terminal result of the acceptance operation.
/// </summary>
[Discriminator("bdgrz.service-engagement.acceptance-recorded", 1)]
public sealed record ServiceEngagementAcceptanceRecorded(Uuid TenantId, Uuid OperationId, string Intent,
    ImmutableContentRef AcceptanceContent, OperationProvenance Operation, ulong Revision,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, INativeOperationFact;
