namespace ParkingTracker;

/// <summary>Помилка валідації вхідних даних бізнес-логіки.</summary>
public class ValidationException : Exception
{
    public ValidationException(string message) : base(message)
    {
    }
}
