using System.Text.Json;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
namespace Badger.Features.ControlMappings.Models;

/// <summary>Complete authored intent, business change and bounded current authority of one native transition.</summary>
public sealed record MappingLineMutation(JsonElement Authored, JsonElement Change, JsonElement Current);
