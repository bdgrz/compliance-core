using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AttestRecords.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AttestRecords.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.attest-records.list-outstanding-attest-delivery-holds", 1)]
public sealed record ListOutstandingAttestDeliveryHolds(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<AttestDeliveryHoldView>>, IProgramReadRequest, ICallable;
