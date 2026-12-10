using DT.SensorIngestion.Presentation.Common;

namespace DT.SensorIngestion.Tests.Presentation;

public class ConfigLoaderTests
{
    [Fact]
    public void Shipped_config_registry_loads_with_every_required_value()
    {
        var settings = ConfigLoader.Load();

        Assert.Equal(5, settings.Processing.AlertCooldownMinutes);
        Assert.Equal(80, settings.Processing.RejectedLineMaxLength);
        Assert.Equal("process", settings.Cli.ProcessCommand);
        Assert.Equal("/aggregate", settings.Api.AggregateRoute);
        Assert.False(string.IsNullOrWhiteSpace(settings.Database.FilePath));
    }

    [Fact]
    public void Default_paths_resolve_inside_the_application_folder_and_can_be_overridden()
    {
        var config = ConfigLoader.Load();

        var database = AppPathHelper.Resolve(config.Database.FilePath);

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "db"), Path.GetDirectoryName(database));
        Assert.Equal("custom.db", AppPathHelper.Resolve(config.Database.FilePath, "custom.db"));
        Assert.Equal(database, AppPathHelper.Resolve(config.Database.FilePath, "  "));
    }

    [Fact]
    public void Default_rules_and_readings_files_are_copied_to_the_application_folder()
    {
        var cli = ConfigLoader.Load().Cli;

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "rules"), Path.GetDirectoryName(AppPathHelper.Resolve(cli.DefaultRulesPath)));
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "readings"), Path.GetDirectoryName(AppPathHelper.Resolve(cli.DefaultReadingsPath)));
        Assert.True(File.Exists(AppPathHelper.Resolve(cli.DefaultRulesPath)));
        Assert.True(File.Exists(AppPathHelper.Resolve(cli.DefaultReadingsPath)));
    }
}