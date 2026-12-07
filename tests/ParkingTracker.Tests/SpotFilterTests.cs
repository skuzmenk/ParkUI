using Xunit;

namespace ParkingTracker.Tests;

public class SpotFilterTests
{
    private readonly List<ParkingSpot> _spots = new()
    {
        new ParkingSpot("E-1", SpotType.Ev),
        new ParkingSpot("E-2", SpotType.Ev, SpotStatus.Occupied),
        new ParkingSpot("D-1", SpotType.Disabled),
        new ParkingSpot("S-1", SpotType.Suv),
        new ParkingSpot("A-1", SpotType.Standard)
    };

    [Fact]
    public void FindFree_EvFilter_ReturnsOnlyFreeEvSpots()
    {
        // Act
        var result = SpotFilter.FindFree(_spots, SpotType.Ev);

        // Assert
        var spot = Assert.Single(result);
        Assert.Equal("E-1", spot.Number);
    }

    [Fact]
    public void FindFree_AllSpotsOfTypeOccupied_ReturnsEmptyList()
    {
        // Arrange
        var spots = new[] { new ParkingSpot("E-2", SpotType.Ev, SpotStatus.Occupied) };

        // Act
        var result = SpotFilter.FindFree(spots, SpotType.Ev);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void FindFree_NoSpots_ReturnsEmptyListWithoutException()
    {
        // Act
        var result = SpotFilter.FindFree(Array.Empty<ParkingSpot>(), SpotType.Suv);

        // Assert
        Assert.Empty(result);
    }

    [Fact]
    public void FindFree_SpotUnderMaintenance_IsExcluded()
    {
        // Arrange
        var spots = new[] { new ParkingSpot("D-2", SpotType.Disabled, SpotStatus.Maintenance) };

        // Act
        var result = SpotFilter.FindFree(spots, SpotType.Disabled);

        // Assert
        Assert.Empty(result);
    }
}
