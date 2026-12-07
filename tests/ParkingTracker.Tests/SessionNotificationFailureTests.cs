using Moq;
using Xunit;

namespace ParkingTracker.Tests;

/// <summary>Stub: сервіс сповіщень імітує збій (PLTSP-9, TC-22).</summary>
public class SessionNotificationFailureTests
{
    private const string Spot = "A-12";
    private readonly DateTime _paidUntil = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    private readonly Mock<INotifier> _notifier = new();
    private readonly SessionNotificationService _service;

    public SessionNotificationFailureTests()
    {
        _service = new SessionNotificationService(_notifier.Object);
    }

    [Fact]
    public void CheckAndNotify_NotifierThrows_DoesNotThrowAndReturnsFalse()
    {
        // Arrange (stub: заздалегідь задана помилка залежності)
        _notifier.Setup(n => n.Send(It.IsAny<string>()))
                 .Throws(new InvalidOperationException("Push-сервіс недоступний"));

        // Act
        var sent = _service.CheckAndNotify(Spot, _paidUntil, _paidUntil.AddMinutes(-4));

        // Assert
        Assert.False(sent);
    }

    [Fact]
    public void CheckAndNotify_NotifierFailedOnce_RetriesOnNextCheck()
    {
        // Arrange (stub: перший виклик — помилка, другий — успіх)
        _notifier.SetupSequence(n => n.Send(It.IsAny<string>()))
                 .Throws(new InvalidOperationException("Push-сервіс недоступний"))
                 .Pass();
        _service.CheckAndNotify(Spot, _paidUntil, _paidUntil.AddMinutes(-4));

        // Act
        var sent = _service.CheckAndNotify(Spot, _paidUntil, _paidUntil.AddMinutes(-3));

        // Assert
        Assert.True(sent);
    }
}
