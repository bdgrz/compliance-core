using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Artifacts.Models;

/// <summary>
/// The result of a conditional content write. <see cref="AlreadyPresent" /> is true only after the stored bytes verify.
/// </summary>
public sealed record ArtifactContentWrite(ArtifactContentReference Content, bool AlreadyPresent);
