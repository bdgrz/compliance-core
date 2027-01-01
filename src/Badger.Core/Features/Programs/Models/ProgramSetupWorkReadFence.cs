using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Work.Commands;
namespace Badger.Features.Programs.Models;

/// <summary>Captures the input-projection watermarks that a derived setup-work read fences.</summary>
public sealed record ProgramSetupWorkReadFence(ProjectionCheckpoint Program,
    ProjectionCheckpoint Boundary);
