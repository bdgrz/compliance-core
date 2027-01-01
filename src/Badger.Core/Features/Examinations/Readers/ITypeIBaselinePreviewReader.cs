using Cntryl.Portia;
using Badger.Features.Examinations.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Readers;

public interface ITypeIBaselinePreviewReader
{
    ValueTask<Result<TypeIBaselinePreview>> ReadAsync(ExaminationEngagementView engagement,
        CancellationToken ct = default);

    ValueTask<Result<TypeIBaselinePreview>> ReadAsync(ExaminationEngagementView engagement,
        Uuid requesterUserId, CancellationToken ct = default) => ReadAsync(engagement, ct);
}
