using Cntryl.Portia;
using Badger.Features.Controls.Models;
namespace Badger.Features.Controls.Rules;

public interface IControlApplicabilityReferenceValidator
{
    ValueTask<Result> ValidateAsync(Uuid tenantId, ControlDraftContent? content,
        CancellationToken ct = default);
}
