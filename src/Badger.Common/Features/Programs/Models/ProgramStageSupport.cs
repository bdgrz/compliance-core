using Cntryl.Portia;
using Badger.Features.Proofs.Models;

namespace Badger.Features.Programs.Models;

/// <summary>The exact committed readiness decision or examination outcome relied on by a stage decision.</summary>
public sealed record ProgramStageSupport(string Kind, Uuid ProgramId, SourceFactLocator Source,
    ImmutableContentRef Snapshot);
