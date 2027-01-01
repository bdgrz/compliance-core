namespace Badger.Features.Versioning.Models;

public enum CommandFailureCode
{
    MissingRecord,
    StateConflict,
    InvalidContent,
    ActorProhibited,
    VersionConflict,
}
