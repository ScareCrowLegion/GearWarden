using System.Collections.Generic;
using System.Linq;

namespace GearWarden.Models;

public sealed class GearWardenWarningCollection
{
    public List<GearWardenWarningModel> Warnings { get; init; } = [];

    public int TotalWarnings => Warnings.Count;

    public int CriticalCount => Warnings.Count(
        warning => warning.Severity == GearWardenWarningSeverity.Critical);

    public int WarningCount => Warnings.Count(
        warning => warning.Severity == GearWardenWarningSeverity.Warning);

    public int InformationCount => Warnings.Count(
        warning => warning.Severity == GearWardenWarningSeverity.Information);
}
