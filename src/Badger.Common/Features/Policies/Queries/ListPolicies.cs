using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Queries;

/// <summary>Lists the program policy inventory, including policies with retired status.</summary>
[Discriminator("bdgrz.policies.list", 1)]
public sealed record ListPolicies(Uuid TenantId, Uuid ProgramId, int? Limit = null,
    string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<PolicySummaryView>>, IProgramReadRequest, ICallable;
