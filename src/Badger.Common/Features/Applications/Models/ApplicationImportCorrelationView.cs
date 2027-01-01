using Cntryl.Portia;
namespace Badger.Features.Applications.Models;

public sealed record ApplicationImportCorrelationView(string Decision, Uuid ApplicationId,
    long? ExpectedApplicationRevision, string Reason, Uuid ActorMemberId,
    string ActorDisplay, DateTimeOffset RecordedAt, long Revision);
