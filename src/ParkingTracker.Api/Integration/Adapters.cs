using System.Security.Cryptography;
using System.Text;
using ParkingTracker.Api.Data;

namespace ParkingTracker.Api.Integration;

/// <summary>Системний годинник із можливістю прискорення часу для демонстрації.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
    TimeSpan Offset { get; }
    void Advance(TimeSpan delta);
    void Reset();
}

public class SimulatedClock : IClock
{
    private TimeSpan _offset = TimeSpan.Zero;
    public DateTime UtcNow => DateTime.UtcNow + _offset;
    public TimeSpan Offset => _offset;
    public void Advance(TimeSpan delta) => _offset += delta;
    public void Reset() => _offset = TimeSpan.Zero;
}

/// <summary>Перемикачі симуляції відмов зовнішніх систем (керуються адміністратором на демо).</summary>
public class SimulationState
{
    /// <summary>approve | decline</summary>
    public string PaymentMode { get; set; } = "approve";
    public bool BarrierFault { get; set; }
    public bool NotifierFault { get; set; }
}

// ---------- Адаптер датчиків і шлагбаума ----------
public interface ISensorGateway
{
    bool IsOccupied(string spot);
    void SetOccupied(string spot, bool occupied);
}

public interface IBarrierController
{
    /// <summary>gate: entry | exit. Повертає false, якщо шлагбаум несправний.</summary>
    bool Open(string gate, string reason);
}

public class SensorSimulator : ISensorGateway
{
    private readonly Dictionary<string, bool> _state = new();
    private readonly IDataAccess _data;
    private readonly IClock _clock;

    public SensorSimulator(IDataAccess data, IClock clock)
    {
        _data = data;
        _clock = clock;
    }

    public bool IsOccupied(string spot) => _state.TryGetValue(spot, out var v) && v;

    public void SetOccupied(string spot, bool occupied)
    {
        if (IsOccupied(spot) == occupied)
        {
            return;
        }

        _state[spot] = occupied;
        _data.AddIntegrationEvent("Sensor", $"Датчик {spot}: {(occupied ? "зайнято" : "вільно")}", _clock.UtcNow);
    }
}

public class BarrierSimulator : IBarrierController
{
    private readonly IDataAccess _data;
    private readonly IClock _clock;
    private readonly SimulationState _sim;

    public BarrierSimulator(IDataAccess data, IClock clock, SimulationState sim)
    {
        _data = data;
        _clock = clock;
        _sim = sim;
    }

    public bool Open(string gate, string reason)
    {
        var label = gate == "entry" ? "в'їзд" : "виїзд";
        if (_sim.BarrierFault)
        {
            _data.AddIntegrationEvent("Barrier", $"Шлагбаум ({label}) НЕСПРАВНИЙ: {reason}", _clock.UtcNow);
            return false;
        }

        _data.AddIntegrationEvent("Barrier", $"Шлагбаум ({label}) відкрито: {reason}", _clock.UtcNow);
        return true;
    }
}

// ---------- Адаптер платіжного шлюзу ----------
public record PaymentResult(bool Success, string Reference, string? Error);

public interface IPaymentGateway
{
    PaymentResult Charge(string method, decimal amount, string description, bool forceDecline);
}

public class PaymentGatewaySimulator : IPaymentGateway
{
    private readonly IDataAccess _data;
    private readonly IClock _clock;
    private readonly SimulationState _sim;

    public PaymentGatewaySimulator(IDataAccess data, IClock clock, SimulationState sim)
    {
        _data = data;
        _clock = clock;
        _sim = sim;
    }

    public PaymentResult Charge(string method, decimal amount, string description, bool forceDecline)
    {
        var reference = "TX-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        if (forceDecline || _sim.PaymentMode == "decline")
        {
            _data.AddIntegrationEvent("Payment", $"{method}: відхилено, {amount:0.00} ₴ ({description})", _clock.UtcNow);
            return new PaymentResult(false, reference, $"Не вдалося підтвердити платіж у {method}.");
        }

        _data.AddIntegrationEvent("Payment", $"{method}: списано {amount:0.00} ₴ ({description}), {reference}", _clock.UtcNow);
        return new PaymentResult(true, reference, null);
    }
}

// ---------- Адаптер сповіщень (Gmail) ----------
public interface INotificationAdapter
{
    bool Send(long? userId, string email, string subject, string message);
}

public class GmailNotificationSimulator : INotificationAdapter
{
    private readonly IDataAccess _data;
    private readonly IClock _clock;
    private readonly SimulationState _sim;

    public GmailNotificationSimulator(IDataAccess data, IClock clock, SimulationState sim)
    {
        _data = data;
        _clock = clock;
        _sim = sim;
    }

    public bool Send(long? userId, string email, string subject, string message)
    {
        var delivered = !_sim.NotifierFault;
        _data.AddNotification(userId, "email", email, subject, message, delivered, _clock.UtcNow);
        return delivered;
    }
}

// ---------- Адаптер Google Maps ----------
public record RouteInfo(double DistanceKm, int EtaMinutes, string MapUrl);

public interface IMapsAdapter
{
    RouteInfo GetRoute(double fromLat, double fromLng, double toLat, double toLng);
}

public class GoogleMapsSimulator : IMapsAdapter
{
    public RouteInfo GetRoute(double fromLat, double fromLng, double toLat, double toLng)
    {
        const double R = 6371;
        double dLat = (toLat - fromLat) * Math.PI / 180, dLng = (toLng - fromLng) * Math.PI / 180;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(fromLat * Math.PI / 180) * Math.Cos(toLat * Math.PI / 180) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        var km = Math.Round(2 * R * Math.Asin(Math.Sqrt(a)) * 1.3, 1); // ×1.3 — поправка на дорожню мережу
        var eta = (int)Math.Ceiling(km / 25 * 60);
        var url = $"https://www.google.com/maps/dir/?api=1&destination={toLat.ToString(System.Globalization.CultureInfo.InvariantCulture)},{toLng.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        return new RouteInfo(km, Math.Max(1, eta), url);
    }
}

// ---------- Генератор QR-кодів ----------
public interface IQrCodeGenerator
{
    string NewPayload(string spot, long userId);
    string RenderSvg(string payload);
}

/// <summary>Симулятор: детермінований квадратний візерунок із трьома «пошуковими» мітками (не сканується реальним зчитувачем).</summary>
public class QrCodeSimulator : IQrCodeGenerator
{
    public string NewPayload(string spot, long userId) => $"PARKUI:{spot}:{userId}:{Guid.NewGuid():N}"[..40];

    public string RenderSvg(string payload)
    {
        const int n = 25;
        var rows = Enumerable.Range(0, n).Select(y => SHA256.HashData(Encoding.UTF8.GetBytes(payload + y))).ToArray();
        bool Finder(int x, int y) => (x < 8 && y < 8) || (x >= n - 8 && y < 8) || (x < 8 && y >= n - 8);
        bool FinderDark(int x, int y)
        {
            int lx = x < 8 ? x : x - (n - 8), ly = y < 8 ? y : y - (n - 8);
            if (lx == 7 || ly == 7) return false;
            return lx is 0 or 6 || ly is 0 or 6 || (lx is >= 2 and <= 4 && ly is >= 2 and <= 4);
        }

        var sb = new StringBuilder($"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {n} {n}' shape-rendering='crispEdges'><rect width='{n}' height='{n}' fill='#fff'/>");
        for (var y = 0; y < n; y++)
        {
            for (var x = 0; x < n; x++)
            {
                var dark = Finder(x, y) ? FinderDark(x, y) : ((rows[y][x / 8] >> (x % 8)) & 1) == 1;
                if (dark) sb.Append($"<rect x='{x}' y='{y}' width='1' height='1'/>");
            }
        }

        return sb.Append("</svg>").ToString();
    }
}
