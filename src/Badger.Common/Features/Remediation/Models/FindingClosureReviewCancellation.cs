using Cntryl.Portia;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Remediation.Models;

/// <summary>The exact accepted review fenced by its proposal's withdrawal, including every source use to settle.</summary>
public sealed record FindingClosureReviewCancellation(NativeFactReference Admission, ImmutableContentRef Intent,
    Uuid RootOperationId, long Generation);
