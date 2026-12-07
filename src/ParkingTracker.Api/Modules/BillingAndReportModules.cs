using System.Globalization;
using System.Text;
using System.Text.Json;
using ParkingTracker.Api.Data;
using ParkingTracker.Api.Integration;

namespace ParkingTracker.Api.Modules;

public class BillingModule : IBillingService
{
    public const decimal DefaultRate = 40m;
    private readonly IDataAccess _data;
    private readonly IPaymentGateway _gateway;
    private readonly INotificationAdapter _notifier;
    private readonly IParkingQuery _parking;
    private readonly IClock _clock;

    public BillingModule(IDataAccess data, IPaymentGateway gateway, INotificationAdapter notifier, IParkingQuery parking, IClock clock)
    {
        _data = data;
        _gateway = gateway;
        _notifier = notifier;
        _parking = parking;
        _clock = clock;
    }

    public decimal GetHourlyRate() => decimal.Parse(_data.GetSetting("HourlyRate") ?? "40", CultureInfo.InvariantCulture);

    public void SetHourlyRate(decimal rate)
    {
        if (rate <= 0m)
        {
            throw new ValidationException("Тариф має бути більшим за нуль.");
        }

        _data.SetSetting("HourlyRate", rate.ToString(CultureInfo.InvariantCulture));
    }

    public SessionView GetSummary(long userId, long sessionId)
    {
        var s = Own(userId, sessionId);
        var elapsed = (int)((s.EndedAt ?? _clock.UtcNow) - s.StartedAt).TotalMinutes;
        return new SessionView(s.Id, s.SpotNumber, s.StartedAt, s.EndedAt, s.State.ToString(), s.Rate, s.Amount, s.Minutes, elapsed, s.Amount, (int)((s.EndedAt ?? _clock.UtcNow) - s.StartedAt).TotalSeconds);
    }

    public PaymentOutcome Pay(long userId, long sessionId, string method, bool simulateFailure)
    {
        var s = Own(userId, sessionId);
        if (s.State != SessionState.PendingPayment)
        {
            throw new ValidationException("Сесія не очікує оплати.");
        }

        if (method is not ("GooglePay" or "ApplePay"))
        {
            throw new ValidationException("Непідтримуваний спосіб оплати.");
        }

        var user = _data.GetUser(userId)!;
        var result = _gateway.Charge(method, s.Amount, $"Паркінг, місце {s.SpotNumber}", simulateFailure);
        if (!result.Success)
        {
            _data.AddPayment(s.Id, method, s.Amount, "Failed", result.Reference, _clock.UtcNow);
            _notifier.Send(userId, user.Email, "Оплата не пройшла", $"Не вдалося оплатити {s.Amount:0.00} ₴ за паркування. Спробуйте ще раз.");
            return new PaymentOutcome(false, result.Error, null);
        }

        var payment = _data.AddPayment(s.Id, method, s.Amount, "Success", result.Reference, _clock.UtcNow);
        _data.UpdateSession(s with { State = SessionState.Paid });
        var points = (int)(s.Amount / 10m);
        _data.SetPoints(userId, user.Points + points);
        _notifier.Send(userId, user.Email, "Оплата успішна", $"Отримано {s.Amount:0.00} ₴. Електронний чек: {payment.Reference}. Нараховано балів: {points}.");
        return new PaymentOutcome(true, null, BuildReceipt(s, payment, points));
    }

    public Receipt? GetReceipt(long userId, long sessionId)
    {
        var s = Own(userId, sessionId);
        var payment = _data.GetPaymentsBySession(sessionId).LastOrDefault(p => p.Status == "Success");
        return payment is null ? null : BuildReceipt(s, payment, (int)(s.Amount / 10m));
    }

    private Receipt BuildReceipt(ParkingSession s, Payment p, int points) =>
        new(s.Id, ParkingQueryModule.ParkingName, s.SpotNumber, p.CreatedAt, s.StartedAt, s.EndedAt ?? p.CreatedAt, s.Minutes, s.Rate, p.Amount, p.Method, p.Reference, points);

    private ParkingSession Own(long userId, long sessionId)
    {
        var s = _data.GetSession(sessionId);
        if (s is null || s.UserId != userId)
        {
            throw new ValidationException("Сесію не знайдено.");
        }

        return s;
    }
}

public class FacilityReportModule : IFacilityReport
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private readonly IDataAccess _data;
    private readonly IParkingQuery _parking;
    private readonly IBillingService _billing;
    private readonly IClock _clock;

    public FacilityReportModule(IDataAccess data, IParkingQuery parking, IBillingService billing, IClock clock)
    {
        _data = data;
        _parking = parking;
        _billing = billing;
        _clock = clock;
    }

    public DashboardView GetDashboard()
    {
        var spots = _parking.GetSpots(false);
        int Count(SpotStatus st) => spots.Count(s => s.Status == st.ToString());
        var now = _clock.UtcNow;
        var sessions = _data.GetSessions(DateTime.MinValue, now.AddDays(1));
        var bookings = _data.GetBookingMetas(DateTime.MinValue, now.AddDays(1));
        return new DashboardView(spots.Count, Count(SpotStatus.Free), Count(SpotStatus.Reserved), Count(SpotStatus.Occupied),
            Count(SpotStatus.Maintenance), bookings.Count(b => b.State == BookingState.Active),
            sessions.Count(s => s.State == SessionState.Active), sessions.Count(s => s.State == SessionState.PendingPayment));
    }

    public OwnerReport GetOwnerReport(DateTime from, DateTime to)
    {
        var key = $"owner:{from:yyyy-MM-dd}:{to:yyyy-MM-dd}"; // ключ по днях, щоб запити з різним «зараз» потрапляли в кеш
        var cached = _data.GetCache(key);
        if (cached is { } c && _clock.UtcNow - c.UpdatedAt < CacheTtl)
        {
            var hit = JsonSerializer.Deserialize<OwnerReport>(c.Json)!;
            return hit with { FromCache = true };
        }

        var payments = _data.GetPayments(from, to);
        var ok = payments.Where(p => p.Status == "Success").ToList();
        var sessions = _data.GetSessions(from, to).Where(s => s.State == SessionState.Paid).ToList();
        var spots = _parking.GetSpots(false);
        var occupied = spots.Count(s => s.Status is nameof(SpotStatus.Occupied) or nameof(SpotStatus.Reserved));
        var evSessions = sessions.Count(s => _data.GetSpot(s.SpotNumber)?.Type == SpotType.Ev);
        var report = new OwnerReport(from, to, ok.Sum(p => p.Amount), ok.Count, payments.Count - ok.Count,
            sessions.Count == 0 ? 0 : (int)sessions.Average(s => s.Minutes),
            spots.Count == 0 ? 0 : occupied * 100 / spots.Count,
            sessions.Count == 0 ? 0 : evSessions * 100 / sessions.Count,
            _billing.GetHourlyRate(),
            ok.GroupBy(p => p.CreatedAt.ToString("yyyy-MM-dd")).OrderBy(g => g.Key).Select(g => new DailyRevenue(g.Key, g.Sum(p => p.Amount))).ToList(),
            _clock.UtcNow, false);
        _data.SetCache(key, JsonSerializer.Serialize(report), _clock.UtcNow);
        return report;
    }

    public string ExportPaymentsCsv(DateTime from, DateTime to)
    {
        var sb = new StringBuilder("id;session;method;amount;status;reference;created\r\n");
        foreach (var p in _data.GetPayments(from, to))
        {
            sb.Append($"{p.Id};{p.SessionId};{p.Method};{p.Amount.ToString("0.00", CultureInfo.InvariantCulture)};{p.Status};{p.Reference};{p.CreatedAt:O}\r\n");
        }

        return sb.ToString();
    }

    public decimal GetTariff() => _billing.GetHourlyRate();

    public void SetTariff(decimal rate) => _billing.SetHourlyRate(rate);
}
