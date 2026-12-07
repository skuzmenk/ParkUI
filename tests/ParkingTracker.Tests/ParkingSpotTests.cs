using Xunit;

namespace ParkingTracker.Tests;

public class ParkingSpotTests
{
    private readonly ParkingSpot _spot = new("A-12", SpotType.Standard);

    [Fact]
    public void Reserve_FreeSpot_BecomesReserved()
    {
        // Act
        _spot.Reserve();

        // Assert
        Assert.Equal(SpotStatus.Reserved, _spot.Status);
    }

    [Fact]
    public void Reserve_AlreadyReserved_ThrowsAndKeepsStatus()
    {
        // Arrange
        _spot.Reserve();

        // Act
        var ex = Assert.Throws<ValidationException>(() => _spot.Reserve());

        // Assert
        Assert.Equal("Місце вже заброньоване або зайняте.", ex.Message);
        Assert.Equal(SpotStatus.Reserved, _spot.Status);
    }

    [Fact]
    public void Reserve_SpotUnderMaintenance_ThrowsNotAvailable()
    {
        // Arrange
        _spot.StartMaintenance();

        // Act
        var ex = Assert.Throws<ValidationException>(() => _spot.Reserve());

        // Assert
        Assert.Equal("Місце недоступне для бронювання.", ex.Message);
    }

    [Fact]
    public void StartMaintenance_FreeSpot_ChangesStatusToMaintenance()
    {
        // Act
        _spot.StartMaintenance();

        // Assert
        Assert.Equal(SpotStatus.Maintenance, _spot.Status);
    }

    [Theory]
    [InlineData(SpotStatus.Reserved)]
    [InlineData(SpotStatus.Occupied)]
    public void StartMaintenance_ReservedOrOccupied_Throws(SpotStatus current)
    {
        // Arrange
        var spot = new ParkingSpot("B-01", SpotType.Ev, current);

        // Act
        var ex = Assert.Throws<ValidationException>(() => spot.StartMaintenance());

        // Assert
        Assert.Equal("Не можна перевести на обслуговування заброньоване або зайняте місце.", ex.Message);
        Assert.Equal(current, spot.Status);
    }

    [Fact]
    public void FinishMaintenance_SpotUnderMaintenance_BecomesFree()
    {
        // Arrange
        _spot.StartMaintenance();

        // Act
        _spot.FinishMaintenance();

        // Assert
        Assert.Equal(SpotStatus.Free, _spot.Status);
    }

    [Fact]
    public void ReleaseExpiredReservation_ReservedSpot_BecomesFree()
    {
        // Arrange
        _spot.Reserve();

        // Act
        _spot.ReleaseExpiredReservation();

        // Assert
        Assert.Equal(SpotStatus.Free, _spot.Status);
    }
}
