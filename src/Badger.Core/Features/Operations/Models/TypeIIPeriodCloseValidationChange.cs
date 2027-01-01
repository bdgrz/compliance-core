using Badger.Features.Boundaries.Rules;
using Badger.Features.Programs.Readers;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.UserIdentities.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Operations.Models;

/// <summary>Complete immutable server reconciliation, separate from the native acceptance envelope.</summary>
public sealed record TypeIIPeriodCloseValidationChange(DurableIntentHeader Header, TypeIIPeriodCloseValidationContent Content)
{
    public const string Schema = "type-ii-period-close-validation-change.v1";
}
