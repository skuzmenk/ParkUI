namespace ParkingTracker.Api.Data;

public static class Roles
{
    public const string Driver = "Driver";
    public const string Admin = "Admin";
    public const string Owner = "Owner";
}

public record UserRecord(long Id, string Login, string PasswordHash, string Salt, string Role, string FullName, string Email, int Points);

/// <summary>Додаткові дані місця (рівень, потужність зарядки), яких немає в ядрі.</summary>
public record SpotInfo(string Number, int Level, double PowerKw, string Connector);

public enum BookingState { Active, Expired, Cancelled, Used }

/// <summary>Власник броні та QR-код (ядро зберігає лише місце й час).</summary>
public record BookingMeta(long BookingId, long UserId, string SpotNumber, string QrPayload, DateTime CreatedAt, DateTime ExpiresAt, BookingState State);

public enum SessionState { Active, PendingPayment, Paid }

public record ParkingSession(
    long Id, long UserId, string SpotNumber, DateTime StartedAt, DateTime? EndedAt,
    SessionState State, decimal Rate, decimal Amount, int Minutes);

public record Payment(long Id, long SessionId, string Method, decimal Amount, string Status, string Reference, DateTime CreatedAt);

public record NotificationRecord(long Id, long? UserId, string Channel, string Recipient, string Subject, string Message, bool Delivered, DateTime CreatedAt);

public record IntegrationEvent(long Id, string Source, string Message, DateTime At);
