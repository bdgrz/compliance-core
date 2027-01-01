using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Content.Services;

/// <summary>Raised when a content id is written again with different content.</summary>
public sealed class ImmutableContentConflictException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ImmutableContentConflictException(string message) : base(message)
    {
    }
}
