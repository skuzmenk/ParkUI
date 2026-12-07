using ParkingTracker;

namespace ParkingTracker.Api.Data;

/// <summary>Ð†Ð½Ñ‚ÐµÑ€Ñ„ÐµÐ¹Ñ Ñ€Ñ–Ð²Ð½Ñ Ð´Ð°Ð½Ð¸Ñ… (IDataAccess Ð· Ð´Ñ–Ð°Ð³Ñ€Ð°Ð¼Ð¸ ÐºÐ¾Ð¼Ð¿Ð¾Ð½ÐµÐ½Ñ‚Ñ–Ð²).</summary>
public interface IDataAccess
{
    // ÐŸÐ°Ñ€ÐºÐ¾Ð¼Ñ–ÑÑ†Ñ (ÑÐ´Ñ€Ð¾)
    ParkingSpot? GetSpot(string number);
    IReadOnlyList<ParkingSpot> GetAllSpots();
    bool UpdateSpot(ParkingSpot spot);
    void AddSpot(ParkingSpot spot, SpotInfo info);
    SpotInfo? GetSpotInfo(string number);
    IReadOnlyList<SpotInfo> GetAllSpotInfo();

    // Ð‘Ñ€Ð¾Ð½ÑŽÐ²Ð°Ð½Ð½Ñ
    void AddBookingMeta(BookingMeta meta);
    BookingMeta? GetBookingMeta(long bookingId);
    BookingMeta? GetActiveBookingMeta(long userId);
    BookingMeta? GetActiveBookingMetaByQr(string qr);
    BookingMeta? GetLatestBookingMeta(long userId);
    IReadOnlyList<BookingMeta> GetBookingMetas(DateTime from, DateTime to);
    bool DeleteBooking(long bookingId);
    void SetBookingState(long bookingId, BookingState state);

    // Ð¡ÐµÑÑ–Ñ— Ñ‚Ð° Ð¿Ð»Ð°Ñ‚ÐµÐ¶Ñ–
    ParkingSession AddSession(long userId, string spot, DateTime startedAt, decimal rate);
    void UpdateSession(ParkingSession session);
    ParkingSession? GetSession(long id);
    ParkingSession? GetOpenSession(long userId);
    IReadOnlyList<ParkingSession> GetSessions(DateTime from, DateTime to);
    bool HasOpenSession(string spot);
    Payment AddPayment(long sessionId, string method, decimal amount, string status, string reference, DateTime at);
    IReadOnlyList<Payment> GetPayments(DateTime from, DateTime to);
    IReadOnlyList<Payment> GetPaymentsBySession(long sessionId);

    // ÐšÐ¾Ñ€Ð¸ÑÑ‚ÑƒÐ²Ð°Ñ‡Ñ– Ñ‚Ð° Ñ‚Ð¾ÐºÐµÐ½Ð¸
    UserRecord? GetUserByLogin(string login);
    UserRecord? GetUser(long id);
    long AddUser(string login, string passwordHash, string salt, string role, string fullName, string email);
    void SetPoints(long userId, int points);
    int CountUsers();
    void SetFullName(long userId, string fullName);
    void AddToken(string token, long userId, DateTime at);
    UserRecord? GetUserByToken(string token);
    void DeleteToken(string token);

    // ÐÐ°Ð»Ð°ÑˆÑ‚ÑƒÐ²Ð°Ð½Ð½Ñ, ÑÐ¿Ð¾Ð²Ñ–Ñ‰ÐµÐ½Ð½Ñ, Ð¶ÑƒÑ€Ð½Ð°Ð» Ñ–Ð½Ñ‚ÐµÐ³Ñ€Ð°Ñ†Ñ–Ð¹, ÐºÐµÑˆ Ð·Ð²Ñ–Ñ‚Ñ–Ð²
    string? GetSetting(string key);
    void SetSetting(string key, string value);
    void AddNotification(long? userId, string channel, string recipient, string subject, string message, bool delivered, DateTime at);
    IReadOnlyList<NotificationRecord> GetNotifications(int limit);
    void AddIntegrationEvent(string source, string message, DateTime at);
    IReadOnlyList<IntegrationEvent> GetIntegrationEvents(int limit);
    (string Json, DateTime UpdatedAt)? GetCache(string key);
    void SetCache(string key, string json, DateTime at);
}


