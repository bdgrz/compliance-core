using Cntryl.Portia;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.auditor-requests.get-sample-selection", 1)]
public sealed record GetSampleSelection(Uuid TenantId, Uuid ProgramId, Uuid SampleSelectionId)
    : IReadOnlyRequest, IRequest<SampleSelectionView>, IProgramReadRequest, ICallable;
