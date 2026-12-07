using Xunit;

namespace ParkingTracker.Tests;

public class BookingTimerTests
{
    private readonly DateTime _createdAt;

    public BookingTimerTests()
    {
        _createdAt = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    }

    [Fact]
    public void GetExpiresAt_BookingCreated_ReturnsFifteenMinutesLater()
    {
        // Act
        var expiresAt = BookingTimer.GetExpiresAt(_createdAt);

        // Assert
        Assert.Equal(new DateTime(2026, 11, 28, 12, 15, 0, DateTimeKind.Utc), expiresAt);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(899, true)]
    [InlineData(900, false)]
    [InlineData(901, false)]
    public void IsActive_ElapsedBoundaries_ReturnsExpected(int elapsedSeconds, bool expected)
    {
        // Arrange
        var now = _createdAt.AddSeconds(elapsedSeconds);

        // Act
        var actual = BookingTimer.IsActive(_createdAt, now);

        // Assert
        Assert.Equal(expected, actual);
    }
}
