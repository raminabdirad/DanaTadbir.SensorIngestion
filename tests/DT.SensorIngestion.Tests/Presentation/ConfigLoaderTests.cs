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
        Assert.Equal("/aggregate", settings.Api.AggregateRoute);
    }

    [Fact]
    public void Shipped_paths_are_absolute_and_the_input_files_exist()
    {
        var config = ConfigLoader.Load();

        Assert.True(Path.IsPathFullyQualified(config.Database.FilePath));
        Assert.True(File.Exists(config.Processing.RulesPath));
        Assert.True(File.Exists(config.Processing.ReadingsPath));
    }
}
