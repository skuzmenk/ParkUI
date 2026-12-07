using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ParkingTracker;

/// <summary>
/// Шар зберігання на SQLite: паркомісця та бронювання.
/// З'єднанням володіє викликаюча сторона (для :memory: воно має лишатись відкритим).
/// Дати зберігаються як UTC-рядки фіксованого формату, тому сортуються лексикографічно й не залежать від культури.
/// </summary>
public class ParkingRepository
{
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
    private readonly SqliteConnection _connection;

    public ParkingRepository(SqliteConnection connection)
    {
        _connection = connection;
        CreateSchema();
    }

    public void AddSpot(ParkingSpot spot)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "INSERT INTO Spots (Number, Type, Status) VALUES ($n, $t, $s)";
        cmd.Parameters.AddWithValue("$n", spot.Number);
        cmd.Parameters.AddWithValue("$t", (int)spot.Type);
        cmd.Parameters.AddWithValue("$s", (int)spot.Status);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Зберігає поточний статус місця. Повертає false, якщо місця немає.</summary>
    public bool UpdateSpot(ParkingSpot spot)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "UPDATE Spots SET Status = $s WHERE Number = $n";
        cmd.Parameters.AddWithValue("$s", (int)spot.Status);
        cmd.Parameters.AddWithValue("$n", spot.Number);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool DeleteSpot(string number)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DELETE FROM Spots WHERE Number = $n";
        cmd.Parameters.AddWithValue("$n", number);
        return cmd.ExecuteNonQuery() > 0;
    }

    public ParkingSpot? GetSpot(string number)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT Number, Type, Status FROM Spots WHERE Number = $n";
        cmd.Parameters.AddWithValue("$n", number);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? ReadSpot(reader) : null;
    }

    public IReadOnlyList<ParkingSpot> GetAllSpots()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT Number, Type, Status FROM Spots ORDER BY Number";
        using var reader = cmd.ExecuteReader();
        var result = new List<ParkingSpot>();
        while (reader.Read())
        {
            result.Add(ReadSpot(reader));
        }

        return result;
    }

    public Booking AddBooking(string spotNumber, DateTime createdAt)
    {
        var expiresAt = BookingTimer.GetExpiresAt(createdAt);
        using var cmd = _connection.CreateCommand();
        cmd.CommandText =
            "INSERT INTO Bookings (SpotNumber, CreatedAt, ExpiresAt) VALUES ($n, $c, $e); SELECT last_insert_rowid()";
        cmd.Parameters.AddWithValue("$n", spotNumber);
        cmd.Parameters.AddWithValue("$c", FormatDate(createdAt));
        cmd.Parameters.AddWithValue("$e", FormatDate(expiresAt));
        var id = (long)cmd.ExecuteScalar()!;
        return new Booking(id, spotNumber, createdAt, expiresAt);
    }

    public bool DeleteBooking(long id)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "DELETE FROM Bookings WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    /// <summary>Броні, створені в проміжку [from, to), від старих до нових.</summary>
    public IReadOnlyList<Booking> GetBookingsByPeriod(DateTime from, DateTime to)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText =
            "SELECT Id, SpotNumber, CreatedAt, ExpiresAt FROM Bookings " +
            "WHERE CreatedAt >= $from AND CreatedAt < $to ORDER BY CreatedAt, Id";
        cmd.Parameters.AddWithValue("$from", FormatDate(from));
        cmd.Parameters.AddWithValue("$to", FormatDate(to));
        using var reader = cmd.ExecuteReader();
        var result = new List<Booking>();
        while (reader.Read())
        {
            result.Add(new Booking(
                reader.GetInt64(0),
                reader.GetString(1),
                ParseDate(reader.GetString(2)),
                ParseDate(reader.GetString(3))));
        }

        return result;
    }

    private void CreateSchema()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE IF NOT EXISTS Spots (Number TEXT PRIMARY KEY, Type INTEGER NOT NULL, Status INTEGER NOT NULL);" +
            "CREATE TABLE IF NOT EXISTS Bookings (Id INTEGER PRIMARY KEY AUTOINCREMENT, SpotNumber TEXT NOT NULL, " +
            "CreatedAt TEXT NOT NULL, ExpiresAt TEXT NOT NULL);";
        cmd.ExecuteNonQuery();
    }

    private static ParkingSpot ReadSpot(SqliteDataReader reader) =>
        new(reader.GetString(0), (SpotType)reader.GetInt32(1), (SpotStatus)reader.GetInt32(2));

    private static string FormatDate(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString(DateFormat, CultureInfo.InvariantCulture);

    private static DateTime ParseDate(string value) =>
        DateTime.ParseExact(value, DateFormat, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
