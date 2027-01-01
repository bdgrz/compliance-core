using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.programs.preview-program-rollover", 1)]
public sealed record PreviewProgramRollover(Uuid TenantId, Uuid ProgramId)
    : IRequest<ProgramRolloverPreview>, IProgramReadRequest, ICallable;
