using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>Lists source provenance; restricted values are always redacted. Target filters must be paired.</summary>
[Discriminator("bdgrz.workforce.source.list", 1)]
public sealed record ListWorkforceSourceObservations(Uuid TenantId, string? TargetKind = null,
    Uuid? TargetId = null, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<WorkforceSourceView>>, IWorkforceRequest, ICallable;
