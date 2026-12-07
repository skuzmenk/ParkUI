using System.Security.Cryptography;
using ParkingTracker.Api.Integration;
using ParkingTracker;

namespace ParkingTracker.Api.Data;

public static class Passwords
{
    public static (string Hash, string Salt) Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        return (Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32)), Convert.ToBase64String(salt));
    }

    public static bool Verify(string password, string hash, string salt) =>
        CryptographicOperations.FixedTimeEquals(
            Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(salt), 100_000, HashAlgorithmName.SHA256, 32),
            Convert.FromBase64String(hash));
}

public static class DbSeeder
{
    public static void Seed(IDataAccess data, ISensorGateway sensors)
    {
        if (data.GetSetting("HourlyRate") is null)
        {
            data.SetSetting("HourlyRate", "40");
        }

        if (data.CountUsers() == 0)
        {
            AddUser(data, "driver", "driver123", Roles.Driver, "Саша", "driver@parkui.demo");
            AddUser(data, "admin", "admin123", Roles.Admin, "Адміністратор", "admin@parkui.demo");
            AddUser(data, "owner", "owner123", Roles.Owner, "Власник паркінгу", "owner@parkui.demo");
        }

        if (data.GetUserByLogin("driver") is { } old && old.FullName != "Саша")
        {
            data.SetFullName(old.Id, "Саша"); // міграція демо-імені
        }

        if (data.GetAllSpots().Count == 0)
        {
            // Рівень 1 — як на макетах Figma; рівень 2 — додаткові місця.
            for (var i = 11; i <= 15; i++) Add(data, $"A-{i}", SpotType.Ev, 1, 22, "Type 2");
            for (var i = 6; i <= 10; i++) Add(data, $"B-{i:00}", SpotType.Standard, 1, 0, "");
            for (var i = 1; i <= 5; i++) Add(data, $"C-{i:00}", SpotType.Standard, 2, 0, "");
            for (var i = 1; i <= 3; i++) Add(data, $"D-{i:00}", SpotType.Ev, 2, 11, "Type 2");
            Add(data, "D-04", SpotType.Disabled, 2, 0, "");
            Add(data, "D-05", SpotType.Suv, 2, 0, "");

            // Початкова картина: частина місць зайнята/на обслуговуванні.
            Set(data, "A-14", SpotStatus.Occupied);
            Set(data, "B-08", SpotStatus.Occupied);
            Set(data, "C-02", SpotStatus.Occupied);
            Set(data, "C-05", SpotStatus.Maintenance);
        }

        foreach (var s in data.GetAllSpots().Where(s => s.Status == SpotStatus.Occupied))
        {
            sensors.SetOccupied(s.Number, true);
        }
    }

    private static void AddUser(IDataAccess data, string login, string password, string role, string name, string email)
    {
        var (hash, salt) = Passwords.Hash(password);
        data.AddUser(login, hash, salt, role, name, email);
    }

    private static void Add(IDataAccess data, string number, SpotType type, int level, double kw, string connector) =>
        data.AddSpot(new ParkingSpot(number, type), new SpotInfo(number, level, kw, connector));

    private static void Set(IDataAccess data, string number, SpotStatus status)
    {
        var spot = data.GetSpot(number)!;
        data.UpdateSpot(new ParkingSpot(number, spot.Type, status));
    }
}
