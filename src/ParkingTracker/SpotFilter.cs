namespace ParkingTracker;

/// <summary>Фільтрація місць за типом (PLTSP-5): повертає лише вільні місця потрібного типу.</summary>
public static class SpotFilter
{
    public static IReadOnlyList<ParkingSpot> FindFree(IEnumerable<ParkingSpot> spots, SpotType type) =>
        spots.Where(s => s.Type == type && s.Status == SpotStatus.Free).ToList();
}
