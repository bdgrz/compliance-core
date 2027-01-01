using Cntryl.Portia;

namespace Badger.Features.Criteria.Services;

/// <summary>A seed step result and its exact binding fact, when applicable.</summary>
readonly record struct CriteriaSeedWriteResult(CriteriaSeedWriteStatus Status, Uuid EvidenceId);
