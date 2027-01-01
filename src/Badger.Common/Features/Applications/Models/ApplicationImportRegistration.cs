using Cntryl.Portia;
namespace Badger.Features.Applications.Models;

public sealed record ApplicationImportRegistration(Uuid BatchId, long Revision,
    string ContentSha256);
