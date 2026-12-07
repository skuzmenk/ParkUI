namespace ParkingTracker;

/// <summary>Бронь місця. Усі моменти часу — UTC.</summary>
public record Booking(long Id, string SpotNumber, DateTime CreatedAt, DateTime ExpiresAt);
