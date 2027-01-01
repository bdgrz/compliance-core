using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Changes.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.changes.list-significant-changes", 1)]
public sealed record ListSignificantChanges(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<SignificantChangeSummaryView>>, IProgramReadRequest, ICallable;
