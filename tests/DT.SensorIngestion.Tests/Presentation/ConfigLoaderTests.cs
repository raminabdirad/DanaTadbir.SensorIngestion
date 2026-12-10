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
    public void Database_path_resolves_from_the_repository_root_and_can_be_overridden()
    {
        var database = ConfigLoader.Load().Database;

        var resolved = DatabasePathHelper.Resolve(database);

        Assert.True(Path.IsPathRooted(resolved));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(resolved))!, database.RootMarker)));
        Assert.Equal("custom.db", DatabasePathHelper.Resolve(database, "custom.db"));
    }
}