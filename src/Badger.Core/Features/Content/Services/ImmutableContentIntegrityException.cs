using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
namespace Badger.Features.Content.Services;

/// <summary>Raised when stored content is missing, corrupt, or does not match the reference used to read it.</summary>
public class ImmutableContentIntegrityException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ImmutableContentIntegrityException(string message) : base(message)
    {
    }
}
