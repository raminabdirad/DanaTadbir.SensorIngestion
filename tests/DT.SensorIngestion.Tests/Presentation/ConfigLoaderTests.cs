using System;
using System.IO;
using Xunit;

namespace DT.SensorIngestion.Tests.Presentation;

public class ConfigLoaderTests
{
    [Fact]
    public void Shipped_config_registry_loads_with_every_required_value()
    {
        var settings = ConfigLoader.Load();

        Assert.Equal(5, settings.Processing.AlertCooldownMinutes);
        Assert.Equal(80, settings.Processing.RejectedLineMaxLength);
        Assert.Equal("/aggregate", settings.Api.AggregateRoute);
    }

    [Fact]
    public void Database_path_is_resolved_and_the_input_folders_are_relative_to_the_application_root()
    {
        var config = ConfigLoader.Load();

        Assert.True(Path.IsPathFullyQualified(config.Database.FilePath));
        Assert.EndsWith(
            Path.Combine("data", "DB", "sensor-ingestion.db"),
            config.Database.FilePath,
            StringComparison.OrdinalIgnoreCase);
        Assert.False(Path.IsPathRooted(config.Processing.ReadingsFolder));
        Assert.False(Path.IsPathRooted(config.Processing.RulesFolder));
        Assert.Equal(
            Path.Combine(AppContext.BaseDirectory, config.Processing.ReadingsFolder),
            config.Processing.ReadingsFolderPath.TrimEnd(Path.DirectorySeparatorChar));
    }

    [Fact]
    public void The_shipped_input_folders_are_copied_next_to_the_application_and_hold_files()
    {
        var processing = ConfigLoader.Load().Processing;

        Assert.NotEmpty(Directory.GetFiles(processing.ReadingsFolderPath, FolderReadingSource.FilePattern));
        Assert.NotEmpty(Directory.GetFiles(processing.RulesFolderPath, RulesFolderLoader.FilePattern));
    }
}
