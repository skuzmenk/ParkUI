using System.Globalization;
using Microsoft.Data.Sqlite;
using ParkingTracker;

namespace ParkingTracker.Api.Data;

/// <summary>
/// Репозиторій (IDataAccess): делегує роботу з місцями й бронями наявному ParkingRepository
/// та додає таблиці користувачів, сесій, платежів, журналів і кешу звітів.
/// Підключення спільне; доступ серіалізується на рівні шлюзу (RequestGate).
/// </summary>
public class SqliteDataAccess : IDataAccess
{
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
    private readonly SqliteConnection _c;
    private readonly ParkingRepository _core;

    public SqliteDataAccess(SqliteConnection connection, ParkingRepository core)
    {
        _c = connection;
        _core = core;
        CreateSchema();
    }

    // ---- Паркомісця (ядро) ----
    public ParkingSpot? GetSpot(string number) => _core.GetSpot(number);
    public IReadOnlyList<ParkingSpot> GetAllSpots() => _core.GetAllSpots();
    public bool UpdateSpot(ParkingSpot spot) => _core.UpdateSpot(spot);

    public void AddSpot(ParkingSpot spot, SpotInfo info)
    {
        _core.AddSpot(spot);
        Exec("INSERT OR REPLACE INTO SpotInfo (Number, Level, PowerKw, Connector) VALUES ($n,$l,$p,$c)",
            ("$n", info.Number), ("$l", info.Level), ("$p", info.PowerKw), ("$c", info.Connector));
    }

    public SpotInfo? GetSpotInfo(string number) =>
        Query("SELECT Number, Level, PowerKw, Connector FROM SpotInfo WHERE Number=$n", ReadSpotInfo, ("$n", number)).FirstOrDefault();

    public IReadOnlyList<SpotInfo> GetAllSpotInfo() =>
        Query("SELECT Number, Level, PowerKw, Connector FROM SpotInfo ORDER BY Number", ReadSpotInfo);

    // ---- Бронювання ----
    public void AddBookingMeta(BookingMeta m) =>
        Exec("INSERT OR REPLACE INTO BookingMeta (BookingId, UserId, SpotNumber, Qr, CreatedAt, ExpiresAt, State) VALUES ($b,$u,$s,$q,$c,$e,$st)",
            ("$b", m.BookingId), ("$u", m.UserId), ("$s", m.SpotNumber), ("$q", m.QrPayload),
            ("$c", Fmt(m.CreatedAt)), ("$e", Fmt(m.ExpiresAt)), ("$st", (int)m.State));

    private const string MetaSelect = "SELECT BookingId, UserId, SpotNumber, Qr, CreatedAt, ExpiresAt, State FROM BookingMeta ";

    public BookingMeta? GetBookingMeta(long bookingId) =>
        Query(MetaSelect + "WHERE BookingId=$b", ReadMeta, ("$b", bookingId)).FirstOrDefault();

    public BookingMeta? GetActiveBookingMeta(long userId) =>
        Query(MetaSelect + "WHERE UserId=$u AND State=0 ORDER BY BookingId DESC", ReadMeta, ("$u", userId)).FirstOrDefault();

    public BookingMeta? GetActiveBookingMetaByQr(string qr) =>
        Query(MetaSelect + "WHERE Qr=$q AND State=0", ReadMeta, ("$q", qr)).FirstOrDefault();

    public BookingMeta? GetLatestBookingMeta(long userId) =>
        Query(MetaSelect + "WHERE UserId=$u ORDER BY BookingId DESC", ReadMeta, ("$u", userId)).FirstOrDefault();

    public IReadOnlyList<BookingMeta> GetBookingMetas(DateTime from, DateTime to) =>
        Query(MetaSelect + "WHERE CreatedAt>=$f AND CreatedAt<$t ORDER BY BookingId DESC", ReadMeta, ("$f", Fmt(from)), ("$t", Fmt(to)));

    public bool DeleteBooking(long bookingId) => _core.DeleteBooking(bookingId);

    public void SetBookingState(long bookingId, BookingState state) =>
        Exec("UPDATE BookingMeta SET State=$s WHERE BookingId=$b", ("$s", (int)state), ("$b", bookingId));

    // ---- Сесії та платежі ----
    private const string SessionSelect = "SELECT Id, UserId, SpotNumber, StartedAt, EndedAt, State, Rate, Amount, Minutes FROM Sessions ";

    public ParkingSession AddSession(long userId, string spot, DateTime startedAt, decimal rate)
    {
        var id = (long)Scalar("INSERT INTO Sessions (UserId, SpotNumber, StartedAt, State, Rate, Amount, Minutes) VALUES ($u,$s,$t,0,$r,0,0); SELECT last_insert_rowid()",
            ("$u", userId), ("$s", spot), ("$t", Fmt(startedAt)), ("$r", (double)rate))!;
        return new ParkingSession(id, userId, spot, startedAt, null, SessionState.Active, rate, 0m, 0);
    }

    public void UpdateSession(ParkingSession s) =>
        Exec("UPDATE Sessions SET EndedAt=$e, State=$st, Amount=$a, Minutes=$m, Rate=$r WHERE Id=$id",
            ("$e", s.EndedAt is null ? null : Fmt(s.EndedAt.Value)), ("$st", (int)s.State),
            ("$a", (double)s.Amount), ("$m", s.Minutes), ("$r", (double)s.Rate), ("$id", s.Id));

    public ParkingSession? GetSession(long id) => Query(SessionSelect + "WHERE Id=$id", ReadSession, ("$id", id)).FirstOrDefault();

    public ParkingSession? GetOpenSession(long userId) =>
        Query(SessionSelect + "WHERE UserId=$u AND State IN (0,1) ORDER BY Id DESC", ReadSession, ("$u", userId)).FirstOrDefault();

    public IReadOnlyList<ParkingSession> GetSessions(DateTime from, DateTime to) =>
        Query(SessionSelect + "WHERE StartedAt>=$f AND StartedAt<$t ORDER BY Id DESC", ReadSession, ("$f", Fmt(from)), ("$t", Fmt(to)));

    public bool HasOpenSession(string spot) =>
        Scalar("SELECT COUNT(*) FROM Sessions WHERE SpotNumber=$s AND State IN (0,1)", ("$s", spot)) is long n && n > 0;

    public Payment AddPayment(long sessionId, string method, decimal amount, string status, string reference, DateTime at)
    {
        var id = (long)Scalar("INSERT INTO Payments (SessionId, Method, Amount, Status, Reference, CreatedAt) VALUES ($s,$m,$a,$st,$r,$c); SELECT last_insert_rowid()",
            ("$s", sessionId), ("$m", method), ("$a", (double)amount), ("$st", status), ("$r", reference), ("$c", Fmt(at)))!;
        return new Payment(id, sessionId, method, amount, status, reference, at);
    }

    private const string PaymentSelect = "SELECT Id, SessionId, Method, Amount, Status, Reference, CreatedAt FROM Payments ";

    public IReadOnlyList<Payment> GetPayments(DateTime from, DateTime to) =>
        Query(PaymentSelect + "WHERE CreatedAt>=$f AND CreatedAt<$t ORDER BY Id", ReadPayment, ("$f", Fmt(from)), ("$t", Fmt(to)));

    public IReadOnlyList<Payment> GetPaymentsBySession(long sessionId) =>
        Query(PaymentSelect + "WHERE SessionId=$s ORDER BY Id", ReadPayment, ("$s", sessionId));

    // ---- Користувачі ----
    private const string UserSelect = "SELECT Id, Login, PasswordHash, Salt, Role, FullName, Email, Points FROM Users ";

    public UserRecord? GetUserByLogin(string login) =>
        Query(UserSelect + "WHERE Login=$l COLLATE NOCASE", ReadUser, ("$l", login)).FirstOrDefault();

    public UserRecord? GetUser(long id) => Query(UserSelect + "WHERE Id=$i", ReadUser, ("$i", id)).FirstOrDefault();

    public long AddUser(string login, string passwordHash, string salt, string role, string fullName, string email) =>
        (long)Scalar("INSERT INTO Users (Login, PasswordHash, Salt, Role, FullName, Email, Points) VALUES ($l,$p,$s,$r,$f,$e,0); SELECT last_insert_rowid()",
            ("$l", login), ("$p", passwordHash), ("$s", salt), ("$r", role), ("$f", fullName), ("$e", email))!;

    public void SetPoints(long userId, int points) => Exec("UPDATE Users SET Points=$p WHERE Id=$i", ("$p", points), ("$i", userId));

    public void SetFullName(long userId, string fullName) => Exec("UPDATE Users SET FullName=$n WHERE Id=$i", ("$n", fullName), ("$i", userId));

    public int CountUsers() => (int)(long)Scalar("SELECT COUNT(*) FROM Users")!;

    public void AddToken(string token, long userId, DateTime at) =>
        Exec("INSERT INTO AuthTokens (Token, UserId, CreatedAt) VALUES ($t,$u,$c)", ("$t", token), ("$u", userId), ("$c", Fmt(at)));

    public UserRecord? GetUserByToken(string token) =>
        Query("SELECT u.Id, u.Login, u.PasswordHash, u.Salt, u.Role, u.FullName, u.Email, u.Points FROM AuthTokens t JOIN Users u ON u.Id=t.UserId WHERE t.Token=$t",
            ReadUser, ("$t", token)).FirstOrDefault();

    public void DeleteToken(string token) => Exec("DELETE FROM AuthTokens WHERE Token=$t", ("$t", token));

    // ---- Налаштування, журнали, кеш ----
    public string? GetSetting(string key) => Scalar("SELECT Value FROM Settings WHERE Key=$k", ("$k", key)) as string;

    public void SetSetting(string key, string value) =>
        Exec("INSERT OR REPLACE INTO Settings (Key, Value) VALUES ($k,$v)", ("$k", key), ("$v", value));

    public void AddNotification(long? userId, string channel, string recipient, string subject, string message, bool delivered, DateTime at) =>
        Exec("INSERT INTO Notifications (UserId, Channel, Recipient, Subject, Message, Delivered, CreatedAt) VALUES ($u,$ch,$r,$s,$m,$d,$c)",
            ("$u", userId), ("$ch", channel), ("$r", recipient), ("$s", subject), ("$m", message), ("$d", delivered ? 1 : 0), ("$c", Fmt(at)));

    public IReadOnlyList<NotificationRecord> GetNotifications(int limit) =>
        Query("SELECT Id, UserId, Channel, Recipient, Subject, Message, Delivered, CreatedAt FROM Notifications ORDER BY Id DESC LIMIT $n",
            r => new NotificationRecord(r.GetInt64(0), r.IsDBNull(1) ? null : r.GetInt64(1), r.GetString(2), r.GetString(3),
                r.GetString(4), r.GetString(5), r.GetInt32(6) == 1, ParseDate(r.GetString(7))), ("$n", limit));

    public void AddIntegrationEvent(string source, string message, DateTime at) =>
        Exec("INSERT INTO IntegrationLog (Source, Message, At) VALUES ($s,$m,$a)", ("$s", source), ("$m", message), ("$a", Fmt(at)));

    public IReadOnlyList<IntegrationEvent> GetIntegrationEvents(int limit) =>
        Query("SELECT Id, Source, Message, At FROM IntegrationLog ORDER BY Id DESC LIMIT $n",
            r => new IntegrationEvent(r.GetInt64(0), r.GetString(1), r.GetString(2), ParseDate(r.GetString(3))), ("$n", limit));

    public (string Json, DateTime UpdatedAt)? GetCache(string key)
    {
        var rows = Query("SELECT Json, UpdatedAt FROM ReportCache WHERE Key=$k", r => (r.GetString(0), ParseDate(r.GetString(1))), ("$k", key));
        return rows.Count == 0 ? null : rows[0];
    }

    public void SetCache(string key, string json, DateTime at) =>
        Exec("INSERT OR REPLACE INTO ReportCache (Key, Json, UpdatedAt) VALUES ($k,$j,$u)", ("$k", key), ("$j", json), ("$u", Fmt(at)));

    // ---- Службові ----
    private void CreateSchema() => Exec(
        "CREATE TABLE IF NOT EXISTS SpotInfo (Number TEXT PRIMARY KEY, Level INTEGER NOT NULL, PowerKw REAL NOT NULL, Connector TEXT NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS BookingMeta (BookingId INTEGER PRIMARY KEY, UserId INTEGER NOT NULL, SpotNumber TEXT NOT NULL, Qr TEXT NOT NULL, CreatedAt TEXT NOT NULL, ExpiresAt TEXT NOT NULL, State INTEGER NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS Sessions (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL, SpotNumber TEXT NOT NULL, StartedAt TEXT NOT NULL, EndedAt TEXT, State INTEGER NOT NULL, Rate REAL NOT NULL, Amount REAL NOT NULL, Minutes INTEGER NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS Payments (Id INTEGER PRIMARY KEY AUTOINCREMENT, SessionId INTEGER NOT NULL, Method TEXT NOT NULL, Amount REAL NOT NULL, Status TEXT NOT NULL, Reference TEXT NOT NULL, CreatedAt TEXT NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS Users (Id INTEGER PRIMARY KEY AUTOINCREMENT, Login TEXT NOT NULL UNIQUE COLLATE NOCASE, PasswordHash TEXT NOT NULL, Salt TEXT NOT NULL, Role TEXT NOT NULL, FullName TEXT NOT NULL, Email TEXT NOT NULL, Points INTEGER NOT NULL DEFAULT 0);" +
        "CREATE TABLE IF NOT EXISTS AuthTokens (Token TEXT PRIMARY KEY, UserId INTEGER NOT NULL, CreatedAt TEXT NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS Settings (Key TEXT PRIMARY KEY, Value TEXT NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS Notifications (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER, Channel TEXT NOT NULL, Recipient TEXT NOT NULL, Subject TEXT NOT NULL, Message TEXT NOT NULL, Delivered INTEGER NOT NULL, CreatedAt TEXT NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS IntegrationLog (Id INTEGER PRIMARY KEY AUTOINCREMENT, Source TEXT NOT NULL, Message TEXT NOT NULL, At TEXT NOT NULL);" +
        "CREATE TABLE IF NOT EXISTS ReportCache (Key TEXT PRIMARY KEY, Json TEXT NOT NULL, UpdatedAt TEXT NOT NULL);");

    private static SpotInfo ReadSpotInfo(SqliteDataReader r) => new(r.GetString(0), r.GetInt32(1), r.GetDouble(2), r.GetString(3));

    private static BookingMeta ReadMeta(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), ParseDate(r.GetString(4)), ParseDate(r.GetString(5)), (BookingState)r.GetInt32(6));

    private static ParkingSession ReadSession(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), ParseDate(r.GetString(3)), r.IsDBNull(4) ? null : ParseDate(r.GetString(4)),
            (SessionState)r.GetInt32(5), (decimal)r.GetDouble(6), (decimal)r.GetDouble(7), r.GetInt32(8));

    private static Payment ReadPayment(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), (decimal)r.GetDouble(3), r.GetString(4), r.GetString(5), ParseDate(r.GetString(6)));

    private static UserRecord ReadUser(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetInt32(7));

    private static string Fmt(DateTime v) => DateTime.SpecifyKind(v, DateTimeKind.Utc).ToString(DateFormat, CultureInfo.InvariantCulture);

    private static DateTime ParseDate(string s) =>
        DateTime.Parse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

    private SqliteCommand Build(string sql, (string, object?)[] ps)
    {
        var cmd = _c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in ps)
        {
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return cmd;
    }

    private int Exec(string sql, params (string, object?)[] ps)
    {
        using var cmd = Build(sql, ps);
        return cmd.ExecuteNonQuery();
    }

    private object? Scalar(string sql, params (string, object?)[] ps)
    {
        using var cmd = Build(sql, ps);
        var v = cmd.ExecuteScalar();
        return v is DBNull ? null : v;
    }

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map, params (string, object?)[] ps)
    {
        using var cmd = Build(sql, ps);
        using var reader = cmd.ExecuteReader();
        var list = new List<T>();
        while (reader.Read())
        {
            list.Add(map(reader));
        }

        return list;
    }
}


