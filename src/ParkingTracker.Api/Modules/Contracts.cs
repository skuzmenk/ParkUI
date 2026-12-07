using ParkingTracker.Api.Integration;

namespace ParkingTracker.Api.Modules;

public record ParkingInfo(
    string Name, string Address, string Hours, double Lat, double Lng, decimal HourlyRate,
    int Total, int Free, int EvTotal, int EvFree, DateTime UpdatedAt);

public record SpotView(
    string Number, int Level, string Type, string Status, double PowerKw, string Connector, decimal HourlyRate);

public record BookingView(long Id, string SpotNumber, DateTime CreatedAt, DateTime ExpiresAt, int RemainingSeconds, string State, string Qr, string QrSvg);

public record SessionView(long Id, string SpotNumber, DateTime StartedAt, DateTime? EndedAt, string State, decimal Rate, decimal Amount, int Minutes, int ElapsedMinutes, decimal CurrentAmount, int ElapsedSeconds);

/// <summary>Стан водія: none | booking | session | pending_payment. lastBooking — для екрана «бронювання знято автоматично».</summary>
public record DriverState(string Kind, BookingView? Booking, SessionView? Session, BookingView? LastBooking, int LoyaltyPoints);

public record Receipt(long SessionId, string Parking, string SpotNumber, DateTime Date, DateTime StartedAt, DateTime EndedAt, int Minutes, decimal Rate, decimal Amount, string Method, string Reference, int PointsEarned);

public record PaymentOutcome(bool Success, string? Error, Receipt? Receipt);

public record DashboardView(int Total, int Free, int Reserved, int Occupied, int Maintenance, int ActiveBookings, int ActiveSessions, int PendingPayments);

public record DailyRevenue(string Day, decimal Revenue);

public record OwnerReport(
    DateTime From, DateTime To, decimal Revenue, int PaidSessions, int FailedPayments, int AverageMinutes,
    int OccupancyPercent, int EvSharePercent, decimal HourlyRate, IReadOnlyList<DailyRevenue> Daily, DateTime GeneratedAt, bool FromCache);

/// <summary>Модуль паркомісць (IParkingQuery): перегляд і фільтрація місць, синхронізація з датчиками.</summary>
public interface IParkingQuery
{
    ParkingInfo GetParking();
    IReadOnlyList<SpotView> GetSpots(bool evOnly);
    SpotView? GetSpot(string number);
    RouteInfo GetRoute(double fromLat, double fromLng);
    void MarkOccupied(string number);
    void MarkFree(string number);
    void StartMaintenance(string number);
    void FinishMaintenance(string number);
}

/// <summary>Модуль бронювання та доступу (IBookingAccess): броні, QR, в'їзд/виїзд, сесії.</summary>
public interface IBookingAccess
{
    BookingView Book(long userId, string spot);
    void CancelBooking(long userId);
    DriverState GetState(long userId);
    SessionView Enter(long userId);
    SessionView EnterByQr(string qr);
    SessionView FinishSession(long userId);
    void CompleteExit(long sessionId);
    int ReleaseExpired();
}

/// <summary>Модуль білінгу та лояльності (IBillingService).</summary>
public interface IBillingService
{
    decimal GetHourlyRate();
    void SetHourlyRate(decimal rate);
    SessionView GetSummary(long userId, long sessionId);
    PaymentOutcome Pay(long userId, long sessionId, string method, bool simulateFailure);
    Receipt? GetReceipt(long userId, long sessionId);
}

/// <summary>Модуль підтримки та звітів (IFacilityReport): адміністрування та звіти власника.</summary>
public interface IFacilityReport
{
    DashboardView GetDashboard();
    OwnerReport GetOwnerReport(DateTime from, DateTime to);
    string ExportPaymentsCsv(DateTime from, DateTime to);
    decimal GetTariff();
    void SetTariff(decimal rate);
}
