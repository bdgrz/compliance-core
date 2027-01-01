using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessControl.Services;

/// <summary>
///     A restricted field value, or an explicit redaction. A redacted field holds no value, so reading
///     <see cref="Value" /> fails instead of yielding a default that could pass for data.
/// </summary>
public sealed class RestrictedField<T>
{
    readonly T _value;

    RestrictedField(T value, bool isRedacted)
    {
        _value = value;
        IsRedacted = isRedacted;
    }

    internal static RestrictedField<T> Redacted { get; } = new(default!, isRedacted: true);

    public bool IsRedacted { get; }

    public T Value => IsRedacted
        ? throw new InvalidOperationException("The field is redacted for this actor.")
        : _value;

    internal static RestrictedField<T> Visible(T value) => new(value, isRedacted: false);
}
