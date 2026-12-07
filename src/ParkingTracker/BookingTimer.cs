namespace ParkingTracker;

/// <summary>Правила броні місця на 15 хвилин (PLTSP-7). Час передається параметром.</summary>
public static class BookingTimer
{
    public static readonly TimeSpan BookingDuration = TimeSpan.FromMinutes(15);

    public static DateTime GetExpiresAt(DateTime createdAt) => createdAt + BookingDuration;

    /// <summary>Бронь активна, доки не настав момент закінчення (рівно 15:00 — вже прострочена).</summary>
    public static bool IsActive(DateTime createdAt, DateTime now) => now < GetExpiresAt(createdAt);
}
