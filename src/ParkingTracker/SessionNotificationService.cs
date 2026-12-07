namespace ParkingTracker;

public class SessionNotificationService
{
    private readonly INotifier _notifier;
    private readonly HashSet<string> _notified = new();

    public SessionNotificationService(INotifier notifier)
    {
        _notifier = notifier;
    }

    /// <summary>
    /// Надсилає водієві сповіщення, якщо до кінця оплаченого часу лишилось не більше 5 хвилин.
    /// Повертає true, якщо сповіщення надіслано. Збій залежності не ламає сесію: спробу буде повторено.
    /// </summary>
    public bool CheckAndNotify(string spotNumber, DateTime paidUntil, DateTime now)
    {
        if (SessionTimer.GetStatus(paidUntil, now) != SessionStatus.Warning)
        {
            return false;
        }

        var key = BuildKey(spotNumber, paidUntil);
        if (_notified.Contains(key))
        {
            return false;
        }

        try
        {
            _notifier.Send(BuildMessage(spotNumber));
        }
        catch (Exception)
        {
            // Зовнішній сервіс недоступний: сповіщення не вважається надісланим.
            return false;
        }

        _notified.Add(key);
        return true;
    }

    // Одне сповіщення на пару «місце + кінець оплаченого часу»: після продовження сесії сповіщення знову можливе.
    private static string BuildKey(string spotNumber, DateTime paidUntil) => $"{spotNumber}|{paidUntil.Ticks}";

    private static string BuildMessage(string spotNumber) =>
        $"Місце {spotNumber}: до кінця оплаченого часу лишилось 5 хвилин. Продовжити паркування?";
}
