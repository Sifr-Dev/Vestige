using System.Globalization;
using RetentionLeak;

var records = 0;
var hold = TimeSpan.FromSeconds(60);
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--records" when i + 1 < args.Length && int.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out var value):
            records = value;
            break;
        case "--hold" when i + 1 < args.Length && int.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds > 0:
            hold = TimeSpan.FromSeconds(seconds);
            break;
        default:
            Console.Error.WriteLine($"Invalid argument: {args[i]}");
            return 2;
    }
}

if (records > 0)
{
    var allocated = new RetainedRecord[records];
    for (var i = 0; i < allocated.Length; i++)
        allocated[i] = RetainedRecord.Create(i);
    Retained.Records = allocated;
}

Console.WriteLine($"RetentionLeak PID {Environment.ProcessId}, records {Retained.Records?.Length ?? 0}");
Console.Out.Flush();
await Task.Delay(hold);
return 0;
