namespace ParkingTracker;

/// <summary>Зовнішня залежність: канал сповіщень водія (push). У тестах підміняється mock/stub.</summary>
public interface INotifier
{
    void Send(string message);
}
