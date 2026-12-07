namespace ParkingTracker;

public static class SessionTimer
{
    /// <summary>За скільки до кінця оплаченого часу водій отримує сповіщення (PLTSP-9).</summary>
    public static readonly TimeSpan WarningThreshold = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Визначає стан сесії за залишком оплаченого часу.
    /// Поточний час передається параметром (без DateTime.Now).
    /// </summary>
    public static SessionStatus GetStatus(DateTime paidUntil, DateTime now)
    {
        var remaining = paidUntil - now;

        if (IsExpired(remaining))
        {
            return SessionStatus.Expired;
        }

        return IsWithinWarningWindow(remaining) ? SessionStatus.Warning : SessionStatus.Normal;
    }

    private static bool IsExpired(TimeSpan remaining) => remaining <= TimeSpan.Zero;

    private static bool IsWithinWarningWindow(TimeSpan remaining) => remaining <= WarningThreshold;
}
