using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Changes.Models;

/// <summary>Immutable proof of the exact before body and one verified business transition.</summary>
public sealed record SignificantChangeMutation(string Kind, string? BeforeSha256, string AfterSha256,
    SignificantChangeView After, bool Changed);
