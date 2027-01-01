using System.Text.Json;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
namespace Badger.Tests.Testing;

/// <summary>The wire form of a contract value, for equality of values whose collections are separate instances.</summary>
static class WireJson
{
    public static string Of<T>(T value) => JsonSerializer.Serialize(value,
        ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(T))!);
}
