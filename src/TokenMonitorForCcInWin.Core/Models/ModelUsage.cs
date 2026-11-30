namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// A model together with the number of running Claude Code instances that currently use it.
/// </summary>
public sealed record ModelUsage(ModelInfo Model, int SessionCount);
