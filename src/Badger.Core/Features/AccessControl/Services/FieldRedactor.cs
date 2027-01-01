using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AccessControl.Services;

/// <summary>One actor's read decision for one field class, resolved once and applied to many values.</summary>
public sealed class FieldRedactor
{
    internal FieldRedactor(FieldClass fieldClass, bool canRead)
    {
        FieldClass = fieldClass;
        CanRead = canRead;
    }

    public FieldClass FieldClass { get; }

    public bool CanRead { get; }

    public RestrictedField<T> Apply<T>(T value) =>
        CanRead ? RestrictedField<T>.Visible(value) : RestrictedField<T>.Redacted;
}
