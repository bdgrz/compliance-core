using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Aggregates;
namespace Badger.Features.UserIdentities.Models;

/// <summary>Development-only identity settings used by the registration handler.</summary>
public sealed record DeveloperUserRegistration(bool Enabled)
{
    public const string Provider = "bdgrz-development";

    public static Uuid IdentifierNamespaceId { get; } =
        Uuid.Parse("8b53bb9d-09b9-5f2b-934c-2f04296d64ee", CultureInfo.InvariantCulture);
}
