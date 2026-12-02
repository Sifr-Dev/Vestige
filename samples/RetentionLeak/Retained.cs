namespace RetentionLeak;

/// <summary>
/// Holds the leaked array for the lifetime of the process. A static field is a normal GC root,
/// so the objects stay reachable after the allocating scope ends.
/// </summary>
internal static class Retained
{
    internal static RetainedRecord[]? Records { get; set; }
}
