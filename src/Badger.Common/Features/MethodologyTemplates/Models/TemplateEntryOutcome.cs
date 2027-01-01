using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Models;

/// <summary>The owning context's terminal answer for one entry in one template-version application.</summary>
public sealed record TemplateEntryOutcome(string EntryKey, string Outcome, Uuid? RecordId, string? RefusalReason,
    NativeFactReference? DestinationSource = null);
