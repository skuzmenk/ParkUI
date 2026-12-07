using Xunit;

namespace ParkingTracker.Tests;

public class ParkingRepositoryTests : RepositoryTestBase
{
    [Fact]
    public void AddSpot_ThenGetSpot_ReturnsSavedData()
    {
        // Arrange
        Repository.AddSpot(new ParkingSpot("E-1", SpotType.Ev));

        // Act
        var loaded = Repository.GetSpot("E-1");

        // Assert
        Assert.NotNull(loaded);
        Assert.Equal(SpotType.Ev, loaded!.Type);
        Assert.Equal(SpotStatus.Free, loaded.Status);
    }

    [Fact]
    public void UpdateSpot_StatusChanged_IsPersisted()
    {
        // Arrange
        var spot = new ParkingSpot("A-12", SpotType.Standard);
        Repository.AddSpot(spot);
        spot.StartMaintenance();

        // Act
        var updated = Repository.UpdateSpot(spot);

        // Assert
        Assert.True(updated);
        Assert.Equal(SpotStatus.Maintenance, Repository.GetSpot("A-12")!.Status);
    }

    [Fact]
    public void DeleteSpot_ExistingSpot_RemovesItAndMissingReturnsFalse()
    {
        // Arrange
        Repository.AddSpot(new ParkingSpot("A-1", SpotType.Standard));

        // Act
        var first = Repository.DeleteSpot("A-1");
        var second = Repository.DeleteSpot("A-1");

        // Assert
        Assert.True(first);
        Assert.False(second);
        Assert.Null(Repository.GetSpot("A-1"));
    }

    [Fact]
    public void GetBookingsByPeriod_ReturnsOnlyBookingsInRangeSortedByCreationTime()
    {
        // Arrange (додаємо навмисно не за порядком)
        Repository.AddBooking("A-3", T0.AddMinutes(30));
        Repository.AddBooking("A-1", T0);
        Repository.AddBooking("A-2", T0.AddMinutes(10));
        Repository.AddBooking("A-9", T0.AddMinutes(60)); // межа "до" — не входить

        // Act
        var result = Repository.GetBookingsByPeriod(T0, T0.AddMinutes(60));

        // Assert
        Assert.Equal(new[] { "A-1", "A-2", "A-3" }, result.Select(b => b.SpotNumber));
    }

    [Fact]
    public void AddBooking_ThenRead_StoresExpirationFifteenMinutesLater()
    {
        // Act
        var booking = Repository.AddBooking("A-1", T0);
        var loaded = Repository.GetBookingsByPeriod(T0, T0.AddSeconds(1)).Single();

        // Assert
        Assert.Equal(booking.Id, loaded.Id);
        Assert.Equal(T0.AddMinutes(15), loaded.ExpiresAt);
    }

    [Fact]
    public void DeleteBooking_ExistingBooking_RemovesIt()
    {
        // Arrange
        var booking = Repository.AddBooking("A-1", T0);

        // Act
        var deleted = Repository.DeleteBooking(booking.Id);

        // Assert
        Assert.True(deleted);
        Assert.Empty(Repository.GetBookingsByPeriod(T0, T0.AddHours(1)));
    }
}
