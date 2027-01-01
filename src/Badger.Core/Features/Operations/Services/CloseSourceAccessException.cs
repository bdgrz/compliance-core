using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Operations.Services;

/// <summary>Complete close capture cannot silently omit a restricted source the current actor cannot read.</summary>
public sealed class CloseSourceAccessException : Exception
{
    public CloseSourceAccessException() : base("The actor cannot capture every required restricted close source.") { }
}
