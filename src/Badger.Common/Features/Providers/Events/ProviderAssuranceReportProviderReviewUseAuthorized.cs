using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SourceUse.Contracts;
namespace Badger.Features.Providers.Events;

/// <summary>
///     The exact assurance report revision is held for one provider review. The use does not advance the public
///     report revision; <paramref name="Revision" /> is the held revision and the report refuses revision while held.
/// </summary>
[Discriminator("bdgrz.provider-assurance-report.provider-assurance-report-provider-review-use-authorized", 1)]
public sealed record ProviderAssuranceReportProviderReviewUseAuthorized(EventStreamAddress Owner, long Revision,
    long Generation, ImmutableContentRef Intent, ImmutableContentRef? SourceProofs, OperationProvenance Operation,
    ImmutableContentRef? FirstResponse, ImmutableContentRef? OperationResult) : DomainEvent, ISourceUseFact;
