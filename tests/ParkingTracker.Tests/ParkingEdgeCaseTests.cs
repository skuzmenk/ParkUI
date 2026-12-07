using Xunit;

namespace ParkingTracker.Tests;

/// <summary>Негативні сценарії та вибірки, що підвищують покриття гілок.</summary>
public class ParkingEdgeCaseTests : RepositoryTestBase
{
    [Fact]
    public void FinishMaintenance_SpotNotUnderMaintenance_Throws()
    {
        // Arrange
        var spot = new ParkingSpot("A-1", SpotType.Standard);

        // Act
        var ex = Assert.Throws<ValidationException>(() => spot.FinishMaintenance());

        // Assert
        Assert.Equal("Місце не перебуває на обслуговуванні.", ex.Message);
    }

    [Fact]
    public void ReleaseExpiredReservation_FreeSpot_KeepsStatus()
    {
        // Arrange
        var spot = new ParkingSpot("A-1", SpotType.Standard);

        // Act
        spot.ReleaseExpiredReservation();

        // Assert
        Assert.Equal(SpotStatus.Free, spot.Status);
    }

    [Fact]
    public void Reserve_OccupiedSpot_ThrowsAlreadyTaken()
    {
        // Arrange
        var spot = new ParkingSpot("A-1", SpotType.Standard, SpotStatus.Occupied);

        // Act
        var ex = Assert.Throws<ValidationException>(() => spot.Reserve());

        // Assert
        Assert.Equal("Місце вже заброньоване або зайняте.", ex.Message);
    }

    [Fact]
    public void GetAllSpots_SeveralSpots_ReturnsThemSortedByNumber()
    {
        // Arrange
        Repository.AddSpot(new ParkingSpot("B-2", SpotType.Suv));
        Repository.AddSpot(new ParkingSpot("A-1", SpotType.Ev));

        // Act
        var result = Repository.GetAllSpots();

        // Assert
        Assert.Equal(new[] { "A-1", "B-2" }, result.Select(s => s.Number));
    }

    [Fact]
    public void ReleaseExpired_SpotNoLongerReserved_RemovesBookingWithoutChangingSpot()
    {
        // Arrange
        Repository.AddSpot(new ParkingSpot("A-12", SpotType.Standard));
        var service = new BookingService(Repository);
        service.BookSpot("A-12", T0);
        Repository.UpdateSpot(new ParkingSpot("A-12", SpotType.Standard, SpotStatus.Occupied));

        // Act
        var released = service.ReleaseExpired(T0.AddMinutes(20));

        // Assert
        Assert.Equal(0, released);
        Assert.Equal(SpotStatus.Occupied, Repository.GetSpot("A-12")!.Status);
        Assert.Empty(Repository.GetBookingsByPeriod(T0, T0.AddHours(1)));
    }

    [Fact]
    public void UpdateSpot_UnknownSpot_ReturnsFalse()
    {
        // Act
        var updated = Repository.UpdateSpot(new ParkingSpot("Z-99", SpotType.Standard));

        // Assert
        Assert.False(updated);
    }
}
