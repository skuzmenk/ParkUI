using System.Globalization;
using ParkingTracker.Api.Data;
using ParkingTracker.Api.Integration;

namespace ParkingTracker.Api.Modules;

public class ParkingQueryModule : IParkingQuery
{
    public const string ParkingName = "Центральний";
    public const string Address = "вул. Хрещатик, 22";
    public const double Lat = 50.4474, Lng = 30.5224;

    private readonly IDataAccess _data;
    private readonly ISensorGateway _sensors;
    private readonly IMapsAdapter _maps;
    private readonly IClock _clock;

    public ParkingQueryModule(IDataAccess data, ISensorGateway sensors, IMapsAdapter maps, IClock clock)
    {
        _data = data;
        _sensors = sensors;
        _maps = maps;
        _clock = clock;
    }

    public decimal Rate => decimal.Parse(_data.GetSetting("HourlyRate") ?? "40", CultureInfo.InvariantCulture);

    public ParkingInfo GetParking()
    {
        var spots = GetSpots(false);
        var ev = spots.Where(s => s.Type == nameof(SpotType.Ev)).ToList();
        return new ParkingInfo(ParkingName, Address, "відкрито 24/7", Lat, Lng, Rate,
            spots.Count, spots.Count(s => s.Status == nameof(SpotStatus.Free)),
            ev.Count, ev.Count(s => s.Status == nameof(SpotStatus.Free)), _clock.UtcNow);
    }

    public IReadOnlyList<SpotView> GetSpots(bool evOnly)
    {
        SyncWithSensors();
        var info = _data.GetAllSpotInfo().ToDictionary(i => i.Number);
        return _data.GetAllSpots()
            .Where(s => !evOnly || s.Type == SpotType.Ev)
            .Select(s => ToView(s, info.GetValueOrDefault(s.Number)))
            .OrderBy(v => v.Level).ThenBy(v => v.Number, StringComparer.Ordinal)
            .ToList();
    }

    public SpotView? GetSpot(string number)
    {
        SyncWithSensors();
        var s = _data.GetSpot(number);
        return s is null ? null : ToView(s, _data.GetSpotInfo(number));
    }

    public RouteInfo GetRoute(double fromLat, double fromLng) => _maps.GetRoute(fromLat, fromLng, Lat, Lng);

    public void MarkOccupied(string number)
    {
        var spot = Require(number);
        spot.Occupy();
        _data.UpdateSpot(spot);
        _sensors.SetOccupied(number, true);
    }

    public void MarkFree(string number)
    {
        var spot = Require(number);
        spot.Vacate();
        _data.UpdateSpot(spot);
        _sensors.SetOccupied(number, false);
    }

    public void StartMaintenance(string number)
    {
        var spot = Require(number);
        spot.StartMaintenance();
        _data.UpdateSpot(spot);
    }

    public void FinishMaintenance(string number)
    {
        var spot = Require(number);
        spot.FinishMaintenance();
        _data.UpdateSpot(spot);
    }

    /// <summary>Узгоджує стан місць із показаннями датчиків (несанкціоноване паркування / виїзд без сесії).</summary>
    private void SyncWithSensors()
    {
        foreach (var spot in _data.GetAllSpots())
        {
            var occupied = _sensors.IsOccupied(spot.Number);
            if (occupied && spot.Status == SpotStatus.Free)
            {
                spot.Occupy();
                _data.UpdateSpot(spot);
            }
            else if (!occupied && spot.Status == SpotStatus.Occupied && !_data.HasOpenSession(spot.Number))
            {
                spot.Vacate();
                _data.UpdateSpot(spot);
            }
        }
    }

    private ParkingSpot Require(string number) =>
        _data.GetSpot(number) ?? throw new ValidationException("Паркомісце не знайдено.");

    private SpotView ToView(ParkingSpot s, SpotInfo? i) =>
        new(s.Number, i?.Level ?? 1, s.Type.ToString(), s.Status.ToString(), i?.PowerKw ?? 0, i?.Connector ?? "", Rate);
}

