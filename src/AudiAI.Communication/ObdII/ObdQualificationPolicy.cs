using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Explicit, fail-closed OBD-II qualification mode. Qualification permits manually requested
/// reads only and never enables automatic vehicle traffic or transport fallback.
/// </summary>
public sealed record ObdQualificationPolicy(ObdQualificationMode Mode)
{
    public static ObdQualificationPolicy Normal { get; } = new(ObdQualificationMode.None);

    public bool IsActive => Mode != ObdQualificationMode.None;

    public bool AllowsAutomaticTraffic => !IsActive;

    public string? RequiredTechnology => Mode switch
    {
        ObdQualificationMode.Vas => "VAS 6154",
        ObdQualificationMode.J2534 => "J2534",
        _ => null
    };

    public static ObdQualificationPolicy FromArgs(IEnumerable<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var vas = args.Contains("--qualify-obd2-vas", StringComparer.Ordinal);
        var j2534 = args.Contains("--qualify-obd2-j2534", StringComparer.Ordinal);
        if (vas && j2534)
        {
            throw new NotSupportedException(
                "OBD-II-kvalificering kräver exakt en transport: VAS eller J2534.");
        }

        return new(vas ? ObdQualificationMode.Vas :
            j2534 ? ObdQualificationMode.J2534 : ObdQualificationMode.None);
    }
}
