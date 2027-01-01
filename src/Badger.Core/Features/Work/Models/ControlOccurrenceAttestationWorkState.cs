using Cntryl.Portia;
using Badger.Features.Operations.Models;
namespace Badger.Features.Work.Models;

public sealed record ControlOccurrenceAttestationWorkState(Uuid AttestationId, int Version,
    Uuid RecorderMemberId, OperatingHolder PerformedBy, DateTimeOffset RecordedAt);
