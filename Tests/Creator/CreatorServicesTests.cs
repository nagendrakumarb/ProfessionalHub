using OpenExamSuite.Creator.Services;

namespace ProfessionalHub.Tests.Creator;

public sealed class CreatorServicesTests
{
    [Fact]
    public void ProviderProfile_CreatesACompleteSevenDayAvailabilityTemplate()
    {
        var days = ProviderProfile.CreateWeek();

        Assert.Equal(7, days.Count);
        Assert.Equal(
            new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" },
            days.Select(day => day.Day));
        Assert.All(days, day => Assert.False(day.Enabled));
    }

    [Fact]
    public void DeploymentHistory_LoadsAsEmptyWhenNoHistoryExists()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "history.json");
        try
        {
            var history = new DeploymentHistoryStore(path);
            Assert.Empty(history.Load());
        }
        finally
        {
            var directory = Path.GetDirectoryName(path)!;
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DeploymentHistory_FailsClosedWhenTheFileIsCorrupt()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "history.json");
        try
        {
            File.WriteAllText(path, "{ not valid json");
            Assert.Empty(new DeploymentHistoryStore(path).Load());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}