using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.PolicyDistribution.Events;

/// <summary>
///     Defines a requirement's first version or an immutable successor version. <paramref name="ContentContent" />
///     is the complete <see cref="TrainingRequirementContent" />; <paramref name="DefineRequestId" /> is the
///     logical operation identity that defined this version.
/// </summary>
[Discriminator("bdgrz.training_requirement.defined", 2)]
public sealed record TrainingRequirementDefined(Uuid TenantId, Uuid ProgramId,
    Uuid RequirementId, string Identifier, long Version, ImmutableContentRef ContentContent,
    string ContentSha256, Uuid DefineRequestId, ActorReference Actor, DateTimeOffset ChangedAt,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult)
    : DomainEvent, INativeOperationFact;
