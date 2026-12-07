using Xunit;

namespace ParkingTracker.Tests;

public class SmokeTests
{
    [Fact]
    public void TestEnvironment_IsConfigured_TrivialTestPasses()
    {
        // Arrange
        const int expected = 4;

        // Act
        var actual = 2 + 2;

        // Assert
        Assert.Equal(expected, actual);
    }
}
