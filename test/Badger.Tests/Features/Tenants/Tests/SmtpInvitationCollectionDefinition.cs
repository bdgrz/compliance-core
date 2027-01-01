using Badger.Features.AccessControl.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

/// <summary>Isolates the process-wide SmtpClient TLS callback from every other test.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SmtpInvitationCollectionDefinition
{
    public const string Name = "SMTP invitation delivery";
}
