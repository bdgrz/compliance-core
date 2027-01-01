using Cntryl.Portia;
namespace Badger.Features.Programs.Models;

public sealed record ProgramSetupWorkView(Uuid TenantId, Uuid ProgramId,
    long ProgramRevision, IReadOnlyList<ProgramSetupWorkItem> Items,
    string? NextBoundaryCursor);
