using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Models;
namespace Badger.Features.Tenants.Events;

/// <summary>A native activation decision bound to the exact authored administrator, email and command identity.</summary>
[Discriminator("bdgrz.tenant.activated", 2)]
public sealed record TenantActivatedV2(Uuid TenantId, Uuid FirstAdministratorUserId, string? FirstAdministratorEmail,
    OperationProvenance Operation, ImmutableContentRef? FirstResponse) : DomainEvent, INativeOperationFact;
