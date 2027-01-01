using Cntryl.Portia;
namespace Badger.Features.Controls.Models;

public sealed record ControlSuccessorRegistration(Uuid ControlId, Uuid DraftVersionId,
    Uuid PredecessorVersionId, long Revision);
