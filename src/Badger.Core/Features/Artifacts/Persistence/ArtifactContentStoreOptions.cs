using Microsoft.Extensions.Configuration;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Artifacts.Persistence;

/// <summary>
/// Settings for the local development content adapter.
/// </summary>
public sealed record ArtifactContentStoreOptions(string? LocalRoot, byte[]? DeliveryKey, long MaxContentLength)
{
    /// <summary>The shortest accepted delivery signing key.</summary>
    public const int MinimumDeliveryKeyLength = 32;

    /// <summary>
    /// Reads the absolute <c>Artifacts:LocalContentRoot</c> and the base64 <c>Artifacts:LocalDeliveryKey</c>.
    /// Missing values leave the adapter failing closed when used. A relative root or an invalid key fails composition,
    /// so split API and worker hosts cannot resolve different directories or start with an unusable key.
    /// </summary>
    public static ArtifactContentStoreOptions FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var root = configuration["Artifacts:LocalContentRoot"];
        if (!string.IsNullOrEmpty(root) && !Path.IsPathFullyQualified(root))
            throw new InvalidOperationException("Artifacts:LocalContentRoot must be an absolute path.");

        var encodedKey = configuration["Artifacts:LocalDeliveryKey"];
        byte[]? key = null;
        if (!string.IsNullOrEmpty(encodedKey))
        {
            try
            {
                key = Convert.FromBase64String(encodedKey);
            }
            catch (FormatException exception)
            {
                throw new InvalidOperationException("Artifacts:LocalDeliveryKey must be base64.", exception);
            }

            if (key.Length < MinimumDeliveryKeyLength)
                throw new InvalidOperationException(
                    $"Artifacts:LocalDeliveryKey must decode to at least {MinimumDeliveryKeyLength} bytes.");
        }

        return new ArtifactContentStoreOptions(root, key, ArtifactContentLimits.MaxContentLength);
    }
}
