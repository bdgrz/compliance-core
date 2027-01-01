using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.SourceFacts.Models;

/// <summary>The exact native source record is not visible yet; durable source consumers may retry.</summary>
public sealed class SourceFactUnavailableException(string message) : SourceFactVerificationException(message);
