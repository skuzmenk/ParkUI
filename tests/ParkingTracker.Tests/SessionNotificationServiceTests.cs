using Moq;
using Xunit;

namespace ParkingTracker.Tests;

public class SessionNotificationServiceTests
{
    private const string Spot = "A-12";
    private readonly DateTime _paidUntil = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    private readonly Mock<INotifier> _notifier = new();
    private readonly SessionNotificationService _service;

    public SessionNotificationServiceTests()
    {
        _service = new SessionNotificationService(_notifier.Object);
    }

    [Fact]
    public void CheckAndNotify_FiveMinutesLeft_SendsNotificationExactlyOnce()
    {
        // Arrange
        var now = _paidUntil.AddMinutes(-5);

        // Act
        var sent = _service.CheckAndNotify(Spot, _paidUntil, now);

        // Assert
        Assert.True(sent);
        _notifier.Verify(n => n.Send(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public void CheckAndNotify_FiveMinutesLeft_MessageContainsSpotNumber()
    {
        // Arrange
        var now = _paidUntil.AddMinutes(-5);

        // Act
        _service.CheckAndNotify(Spot, _paidUntil, now);

        // Assert
        _notifier.Verify(n => n.Send(It.Is<string>(m => m.Contains(Spot))), Times.Once);
    }

    [Fact]
    public void CheckAndNotify_MoreThanFiveMinutesLeft_DoesNotNotify()
    {
        // Arrange
        var now = _paidUntil.AddSeconds(-301);

        // Act
        var sent = _service.CheckAndNotify(Spot, _paidUntil, now);

        // Assert
        Assert.False(sent);
        _notifier.Verify(n => n.Send(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void CheckAndNotify_SessionExpired_DoesNotNotify()
    {
        // Arrange
        var now = _paidUntil;

        // Act
        var sent = _service.CheckAndNotify(Spot, _paidUntil, now);

        // Assert
        Assert.False(sent);
        _notifier.Verify(n => n.Send(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void CheckAndNotify_CalledTwiceInWarningWindow_NotifiesOnlyOnce()
    {
        // Arrange
        _service.CheckAndNotify(Spot, _paidUntil, _paidUntil.AddMinutes(-5));

        // Act
        var sentAgain = _service.CheckAndNotify(Spot, _paidUntil, _paidUntil.AddMinutes(-3));

        // Assert
        Assert.False(sentAgain);
        _notifier.Verify(n => n.Send(It.IsAny<string>()), Times.Once);
    }
}
