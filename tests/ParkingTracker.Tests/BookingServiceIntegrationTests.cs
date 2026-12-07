using Xunit;

namespace ParkingTracker.Tests;

/// <summary>Наскрізні тести: бізнес-логіка → репозиторій → SQLite у пам'яті.</summary>
public class BookingServiceIntegrationTests : RepositoryTestBase
{
    private readonly BookingService _service;

    public BookingServiceIntegrationTests()
    {
        _service = new BookingService(Repository);
        Repository.AddSpot(new ParkingSpot("A-12", SpotType.Standard));
    }

    [Fact]
    public void BookSpot_FreeSpot_PersistsReservedStatusAndBooking()
    {
        // Act
        var booking = _service.BookSpot("A-12", T0);

        // Assert
        Assert.Equal(SpotStatus.Reserved, Repository.GetSpot("A-12")!.Status);
        Assert.Equal(T0.AddMinutes(15), booking.ExpiresAt);
        Assert.Single(Repository.GetBookingsByPeriod(T0, T0.AddHours(1)));
    }

    [Fact]
    public void BookSpot_SecondAttempt_ThrowsAndDoesNotDuplicateBooking()
    {
        // Arrange
        _service.BookSpot("A-12", T0);

        // Act
        Assert.Throws<ValidationException>(() => _service.BookSpot("A-12", T0.AddSeconds(5)));

        // Assert
        Assert.Single(Repository.GetBookingsByPeriod(T0, T0.AddHours(1)));
    }

    [Fact]
    public void BookSpot_UnknownSpot_ThrowsNotFound()
    {
        // Act
        var ex = Assert.Throws<ValidationException>(() => _service.BookSpot("Z-99", T0));

        // Assert
        Assert.Equal("Паркомісце не знайдено.", ex.Message);
    }

    [Fact]
    public void ReleaseExpired_AfterFifteenMinutes_FreesSpotAndRemovesBooking()
    {
        // Arrange
        _service.BookSpot("A-12", T0);

        // Act
        var released = _service.ReleaseExpired(T0.AddMinutes(15));

        // Assert
        Assert.Equal(1, released);
        Assert.Equal(SpotStatus.Free, Repository.GetSpot("A-12")!.Status);
        Assert.Empty(Repository.GetBookingsByPeriod(T0, T0.AddHours(1)));
    }

    [Fact]
    public void ReleaseExpired_BeforeFifteenMinutes_KeepsReservation()
    {
        // Arrange
        _service.BookSpot("A-12", T0);

        // Act
        var released = _service.ReleaseExpired(T0.AddMinutes(14).AddSeconds(59));

        // Assert
        Assert.Equal(0, released);
        Assert.Equal(SpotStatus.Reserved, Repository.GetSpot("A-12")!.Status);
    }
}
