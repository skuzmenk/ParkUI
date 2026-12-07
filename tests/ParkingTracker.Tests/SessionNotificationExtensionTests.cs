using Moq;
using Xunit;

namespace ParkingTracker.Tests;

/// <summary>Тест, доданий після мутації M3 (ключ дедуплікації без paidUntil пережив усі тести).</summary>
public class SessionNotificationExtensionTests
{
    private readonly Mock<INotifier> _notifier = new();
    private readonly SessionNotificationService _service;

    public SessionNotificationExtensionTests()
    {
        _service = new SessionNotificationService(_notifier.Object);
    }

    [Fact]
    public void CheckAndNotify_SessionExtended_NotifiesAgainForNewPaidTime()
    {
        // Arrange
        var firstEnd = new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
        var extendedEnd = firstEnd.AddHours(1);
        _service.CheckAndNotify("A-12", firstEnd, firstEnd.AddMinutes(-4));

        // Act
        var sent = _service.CheckAndNotify("A-12", extendedEnd, extendedEnd.AddMinutes(-4));

        // Assert
        Assert.True(sent);
        _notifier.Verify(n => n.Send(It.IsAny<string>()), Times.Exactly(2));
    }
}
