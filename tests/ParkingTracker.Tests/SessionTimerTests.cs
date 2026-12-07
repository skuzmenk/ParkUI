using Xunit;

namespace ParkingTracker.Tests;

public class SessionTimerTests
{
    private readonly DateTime _paidUntil;

    public SessionTimerTests()
    {
        // Фікстура: кінець оплаченого часу фіксований, незалежний від часової зони та годинника ОС.
        _paidUntil = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    }

    // Залишок у секундах: 301 -> 5:01, 300 -> 5:00, 1 -> 0:01, 0 -> 0:00, -1 -> прострочено.
    [Theory]
    [InlineData(600, SessionStatus.Normal)]
    [InlineData(301, SessionStatus.Normal)]
    [InlineData(300, SessionStatus.Warning)]
    [InlineData(1, SessionStatus.Warning)]
    [InlineData(0, SessionStatus.Expired)]
    [InlineData(-1, SessionStatus.Expired)]
    public void GetStatus_RemainingTimeBoundaries_ReturnsExpectedStatus(
        int remainingSeconds, SessionStatus expected)
    {
        // Arrange
        var now = _paidUntil.AddSeconds(-remainingSeconds);

        // Act
        var actual = SessionTimer.GetStatus(_paidUntil, now);

        // Assert
        Assert.Equal(expected, actual);
    }
}
