using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for counting and formatting the models of several running instances.
/// </summary>
public sealed class ModelUsageAggregatorTests
{
    [Fact]
    public void Aggregate_CountsPerModel_MostUsedFirst()
    {
        IReadOnlyList<ModelUsage> models = ModelUsageAggregator.Aggregate(
            ["claude-sonnet-5-5", "claude-opus-5-5", "claude-opus-5-5"]);

        Assert.Equal(2, models.Count);
        Assert.Equal("Opus 5.5", models[0].Model.DisplayName);
        Assert.Equal(2, models[0].SessionCount);
        Assert.Equal("Sonnet 5.5", models[1].Model.DisplayName);
        Assert.Equal(1, models[1].SessionCount);
    }

    [Fact]
    public void Aggregate_GroupsIdsWithSameDisplayName()
    {
        IReadOnlyList<ModelUsage> models = ModelUsageAggregator.Aggregate(
            ["claude-opus-5-5", "claude-opus-5-5[1m]", "claude-opus-5-5-20260101"]);

        ModelUsage single = Assert.Single(models);
        Assert.Equal(3, single.SessionCount);
    }

    [Fact]
    public void Aggregate_SameCount_SortedByName()
    {
        IReadOnlyList<ModelUsage> models = ModelUsageAggregator.Aggregate(["claude-sonnet-5-5", "claude-haiku-5-5"]);

        Assert.Equal(["Haiku 5.5", "Sonnet 5.5"], models.Select(m => m.Model.DisplayName));
    }

    [Fact]
    public void FormatBadge_SingleInstance_ShowsNameOnly()
    {
        IReadOnlyList<ModelUsage> models = ModelUsageAggregator.Aggregate(["claude-opus-5-5"]);

        Assert.Equal("Opus 5.5", ModelUsageAggregator.FormatBadge(models, fallback: null));
    }

    [Fact]
    public void FormatBadge_SeveralInstances_ShowsCounts()
    {
        IReadOnlyList<ModelUsage> models = ModelUsageAggregator.Aggregate(
            ["claude-opus-5-5", "claude-sonnet-5-5", "claude-opus-5-5"]);

        Assert.Equal("Opus 5.5 ×2 · Sonnet 5.5 ×1", ModelUsageAggregator.FormatBadge(models, fallback: null));
    }

    [Fact]
    public void FormatBadge_SameModelTwice_ShowsCount()
    {
        IReadOnlyList<ModelUsage> models = ModelUsageAggregator.Aggregate(["claude-opus-5-5", "claude-opus-5-5"]);

        Assert.Equal("Opus 5.5 ×2", ModelUsageAggregator.FormatBadge(models, fallback: null));
    }

    [Fact]
    public void FormatBadge_NoInstances_UsesFallback()
    {
        ModelInfo fallback = new("claude-opus-4-8", "Opus 4.8");

        Assert.Equal("Opus 4.8", ModelUsageAggregator.FormatBadge([], fallback));
        Assert.Equal(string.Empty, ModelUsageAggregator.FormatBadge([], fallback: null));
    }
}
