using Cntryl.Portia;
namespace Badger.Features.Programs.Models;

public sealed record ProgramSetupWorkItem(string Code, string Detail,
    string SourceType, Uuid? SourceId);
