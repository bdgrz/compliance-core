using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.SourceFacts.Services;

/// <summary>Raised when a source fact is missing or a proof does not match the stored record.</summary>
public class SourceFactVerificationException : Exception
{
    /// <summary>Creates the exception.</summary>
    public SourceFactVerificationException(string message) : base(message)
    {
    }
}
