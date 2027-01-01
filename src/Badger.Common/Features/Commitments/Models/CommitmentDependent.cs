using Cntryl.Portia;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentDependent(string Context, string RecordType, Uuid RecordId,
    string Relationship);
