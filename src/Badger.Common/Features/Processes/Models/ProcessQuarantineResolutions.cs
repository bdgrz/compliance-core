namespace Badger.Features.Processes.Models;

/// <summary>What an operator may decide for a quarantined process.</summary>
public static class ProcessQuarantineResolutions
{
    /// <summary>Run the process again from the step that failed.</summary>
    public const string Resume = "resume";

    /// <summary>Fence the operation through the abort receivers, then settle and release what it held.</summary>
    public const string Abort = "abort";

    public static bool IsKnown(string? value) => value is Resume or Abort;
}
