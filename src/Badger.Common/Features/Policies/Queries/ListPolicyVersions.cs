using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Policies.Queries;

/// <summary>Lists every retained immutable version, including superseded and retired versions.</summary>
[Discriminator("bdgrz.policy.versions.list", 1)]
public sealed record ListPolicyVersions(Uuid TenantId, Uuid ProgramId, Uuid PolicyId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<PolicyVersionView>>, IProgramReadRequest, ICallable;
