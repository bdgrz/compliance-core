using Cntryl.Portia;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentDraftRegistration(Uuid DraftId, string Kind,
    string Identifier, long Revision);
