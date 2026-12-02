namespace RetentionLeak;

/// <summary>
/// A deliberately wide value type so one array of these records carries a measurable payload
/// inside the array object itself. Eight longs plus the array header make 64 bytes per record.
/// </summary>
internal readonly struct RetainedRecord
{
    private readonly long _a;
    private readonly long _b;
    private readonly long _c;
    private readonly long _d;
    private readonly long _e;
    private readonly long _f;
    private readonly long _g;
    private readonly long _h;

    private RetainedRecord(long a, long b, long c, long d, long e, long f, long g, long h)
    {
        _a = a;
        _b = b;
        _c = c;
        _d = d;
        _e = e;
        _f = f;
        _g = g;
        _h = h;
    }

    public static RetainedRecord Create(int seed) =>
        new(seed, seed + 1L, seed + 2L, seed + 3L, seed + 4L, seed + 5L, seed + 6L, seed + 7L);
}
