using Badger.Features.AccessControl.Models;
using Badger.Features.Controls.Contracts;
namespace Badger.Features.Controls.Models;

/// <summary>All business changes of one accepted command; successor/withdrawal changes publish atomically.</summary>
public sealed record ControlMutationContent(IReadOnlyList<IControlMutationContent> Changes,
    IReadOnlyList<SeparationOfDutiesWaiverProof>? Waivers = null, IControlMutationContent? Receipt = null);
