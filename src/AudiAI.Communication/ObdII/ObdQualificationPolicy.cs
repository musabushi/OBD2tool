using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Explicit, fail-closed OBD-II qualification policy. Qualification requires both a transport
/// flag and an explicit HW04-HW12 scenario identifier that belongs to that transport.
/// Qualification permits manually requested read-only traffic for that scenario only and
/// never enables automatic vehicle traffic or transport fallback.
/// </summary>
public sealed record ObdQualificationPolicy
{
    public const string ScenarioArgument = "--qualify-scenario";

    public ObdQualificationPolicy(
        ObdQualificationMode mode,
        ObdQualificationScenario scenario = ObdQualificationScenario.None)
    {
        if (mode == ObdQualificationMode.None)
        {
            if (scenario != ObdQualificationScenario.None)
            {
                throw new NotSupportedException(
                    "En scenarieidentifierare kräver --qualify-obd2-vas eller --qualify-obd2-j2534.");
            }
        }
        else if (!IsScenarioValidForMode(scenario, mode))
        {
            throw new NotSupportedException(
                $"OBD-II-kvalificering ({mode}) kräver en giltig scenarieidentifierare: " +
                "HW04-HW09 för VAS och HW10-HW12 för J2534.");
        }

        Mode = mode;
        Scenario = scenario;
    }

    public static ObdQualificationPolicy Normal { get; } = new(ObdQualificationMode.None);

    public ObdQualificationMode Mode { get; }

    public ObdQualificationScenario Scenario { get; }

    public bool IsActive => Mode != ObdQualificationMode.None;

    public bool AllowsAutomaticTraffic => !IsActive;

    public string? RequiredTechnology => Mode switch
    {
        ObdQualificationMode.Vas => "VAS 6154",
        ObdQualificationMode.J2534 => "J2534",
        _ => null
    };

    /// <summary>The transport that owns a scenario; <see cref="ObdQualificationMode.None"/> rejects it.</summary>
    public static ObdQualificationMode RequiredMode(ObdQualificationScenario scenario) => scenario switch
    {
        ObdQualificationScenario.HW04 or
        ObdQualificationScenario.HW05 or
        ObdQualificationScenario.HW06 or
        ObdQualificationScenario.HW07 or
        ObdQualificationScenario.HW08 or
        ObdQualificationScenario.HW09 => ObdQualificationMode.Vas,
        ObdQualificationScenario.HW10 or
        ObdQualificationScenario.HW11 or
        ObdQualificationScenario.HW12 => ObdQualificationMode.J2534,
        _ => ObdQualificationMode.None
    };

    public static bool IsScenarioValidForMode(ObdQualificationScenario scenario, ObdQualificationMode mode) =>
        mode != ObdQualificationMode.None && RequiredMode(scenario) == mode;

    /// <summary>Arguments that reproduce this qualification policy in a child bridge host.</summary>
    public IReadOnlyList<string> ToBridgeArguments()
    {
        if (!IsActive)
        {
            return Array.Empty<string>();
        }

        var transportFlag = Mode == ObdQualificationMode.Vas
            ? "--qualify-obd2-vas"
            : "--qualify-obd2-j2534";
        return [transportFlag, ScenarioArgument, Scenario.ToString()];
    }

    public static ObdQualificationPolicy FromArgs(IEnumerable<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var arguments = args as IReadOnlyList<string> ?? args.ToArray();
        var vas = arguments.Contains("--qualify-obd2-vas", StringComparer.Ordinal);
        var j2534 = arguments.Contains("--qualify-obd2-j2534", StringComparer.Ordinal);
        if (vas && j2534)
        {
            throw new NotSupportedException(
                "OBD-II-kvalificering kräver exakt en transport: VAS eller J2534.");
        }

        var scenario = ObdQualificationScenario.None;
        var scenarioSpecified = false;
        for (var index = 0; index < arguments.Count; index++)
        {
            if (!string.Equals(arguments[index], ScenarioArgument, StringComparison.Ordinal))
            {
                continue;
            }

            if (scenarioSpecified)
            {
                throw new NotSupportedException(
                    $"Argumentet {ScenarioArgument} får bara anges en gång.");
            }

            if (index + 1 >= arguments.Count ||
                string.IsNullOrWhiteSpace(arguments[index + 1]) ||
                arguments[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new NotSupportedException(
                    $"Argumentet {ScenarioArgument} kräver en scenarieidentifierare (HW04-HW12).");
            }

            var value = arguments[index + 1];
            if (!Enum.TryParse<ObdQualificationScenario>(value, ignoreCase: false, out var parsed) ||
                parsed == ObdQualificationScenario.None ||
                RequiredMode(parsed) == ObdQualificationMode.None)
            {
                throw new NotSupportedException(
                    $"Ogiltig scenarieidentifierare '{value}'. Tillåtna värden är HW04-HW12.");
            }

            scenario = parsed;
            scenarioSpecified = true;
            index++;
        }

        if (!vas && !j2534)
        {
            if (scenarioSpecified)
            {
                throw new NotSupportedException(
                    "En scenarieidentifierare kräver --qualify-obd2-vas eller --qualify-obd2-j2534.");
            }

            return Normal;
        }

        if (!scenarioSpecified)
        {
            throw new NotSupportedException(
                $"OBD-II-kvalificering kräver en explicit scenarieidentifierare: {ScenarioArgument} HW04-HW12.");
        }

        var mode = vas ? ObdQualificationMode.Vas : ObdQualificationMode.J2534;
        if (!IsScenarioValidForMode(scenario, mode))
        {
            throw new NotSupportedException(
                $"Scenarie {scenario} tillhör inte transporten {mode}. " +
                "HW04-HW09 körs över VAS och HW10-HW12 över J2534.");
        }

        return new ObdQualificationPolicy(mode, scenario);
    }
}
