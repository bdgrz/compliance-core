using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Programs.Contracts;
using Badger.Features.Examinations.Models;

namespace Badger.Features.Examinations.Commands;

/// <summary>Internal reaction to an exact committed management sign-off.</summary>
[Discriminator("bdgrz.examinations.close-examination", 1)]
public sealed record CloseExamination(Uuid TenantId, Uuid ProgramId, Uuid ExaminationId,
    ExaminationClosure Closure) : IRequest, IProgramScopedRequest;
