using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;
using ParkingTracker;
using ParkingTracker.Api;
using ParkingTracker.Api.Data;
using ParkingTracker.Api.Gateway;
using ParkingTracker.Api.Integration;
using ParkingTracker.Api.Modules;

var builder = WebApplication.CreateBuilder(args);

var dbPath = builder.Configuration["Database:Path"]
             ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "parkui.db");
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dbPath))!);
var connection = new SqliteConnection($"Data Source={dbPath}");
connection.Open();

builder.Services.AddParkUi(connection);
builder.Services.AddHostedService<BookingExpiryWorker>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
DbSeeder.Seed(app.Services.GetRequiredService<IDataAccess>(), app.Services.GetRequiredService<ISensorGateway>());

app.UseDefaultFiles();
app.UseStaticFiles();

// ---- API Gateway: серіалізація запитів + єдина обробка помилок ----
app.Use(async (ctx, next) =>
{
    if (!ctx.Request.Path.StartsWithSegments("/api"))
    {
        await next();
        return;
    }

    var gate = ctx.RequestServices.GetRequiredService<RequestGate>().Semaphore;
    await gate.WaitAsync();
    try
    {
        await next();
    }
    catch (ValidationException ex)
    {
        ctx.Response.StatusCode = 409;
        await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    catch (ApiException ex)
    {
        ctx.Response.StatusCode = ex.Status;
        await ctx.Response.WriteAsJsonAsync(new { error = ex.Message });
    }
    finally
    {
        gate.Release();
    }
});

UserRecord Auth(HttpContext ctx, params string[] roles)
{
    var header = ctx.Request.Headers.Authorization.ToString();
    var token = header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header[7..] : null;
    var user = ctx.RequestServices.GetRequiredService<AuthService>().Authenticate(token)
               ?? throw new ApiException(401, "Потрібна автентифікація.");
    if (roles.Length > 0 && !roles.Contains(user.Role))
    {
        throw new ApiException(403, "Недостатньо прав для цієї дії.");
    }

    return user;
}

T Svc<T>(HttpContext ctx) where T : notnull => ctx.RequestServices.GetRequiredService<T>();

DateTime Parse(string? value, DateTime fallback) =>
    DateTime.TryParse(value, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d) ? d : fallback;

var api = app.MapGroup("/api");

api.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// ---- Автентифікація ----
api.MapPost("/auth/login", (LoginRequest r, HttpContext c) => Results.Ok(Svc<AuthService>(c).Login(r.Login, r.Password)));
api.MapGet("/auth/me", (HttpContext c) =>
{
    var u = Auth(c);
    return Results.Ok(new { u.Id, u.Login, u.FullName, u.Role, u.Email, u.Points });
});
api.MapPost("/auth/logout", (HttpContext c) =>
{
    Auth(c);
    Svc<AuthService>(c).Logout(c.Request.Headers.Authorization.ToString()[7..]);
    return Results.NoContent();
});

// ---- Паркомісця (IParkingQuery) ----
api.MapGet("/parking", (HttpContext c) => { Auth(c); return Results.Ok(Svc<IParkingQuery>(c).GetParking()); });
api.MapGet("/spots", (HttpContext c, bool? ev) => { Auth(c); return Results.Ok(Svc<IParkingQuery>(c).GetSpots(ev == true)); });
api.MapGet("/spots/{number}", (HttpContext c, string number) =>
{
    Auth(c);
    return Svc<IParkingQuery>(c).GetSpot(number) is { } s ? Results.Ok(s) : Results.NotFound(new { error = "Паркомісце не знайдено." });
});
api.MapGet("/parking/route", (HttpContext c, double lat, double lng) => { Auth(c); return Results.Ok(Svc<IParkingQuery>(c).GetRoute(lat, lng)); });

// ---- Водій: бронювання, доступ, сесія, оплата ----
api.MapGet("/driver/state", (HttpContext c) => Results.Ok(Svc<IBookingAccess>(c).GetState(Auth(c, Roles.Driver).Id)));
api.MapPost("/bookings", (HttpContext c, BookRequest r) => Results.Ok(Svc<IBookingAccess>(c).Book(Auth(c, Roles.Driver).Id, r.Spot)));
api.MapDelete("/bookings/current", (HttpContext c) => { Svc<IBookingAccess>(c).CancelBooking(Auth(c, Roles.Driver).Id); return Results.NoContent(); });
api.MapPost("/access/enter", (HttpContext c) => Results.Ok(Svc<IBookingAccess>(c).Enter(Auth(c, Roles.Driver).Id)));
api.MapPost("/sessions/finish", (HttpContext c) => Results.Ok(Svc<IBookingAccess>(c).FinishSession(Auth(c, Roles.Driver).Id)));
api.MapGet("/sessions/{id:long}/summary", (HttpContext c, long id) => Results.Ok(Svc<IBillingService>(c).GetSummary(Auth(c, Roles.Driver).Id, id)));
api.MapGet("/sessions/{id:long}/receipt", (HttpContext c, long id) =>
    Svc<IBillingService>(c).GetReceipt(Auth(c, Roles.Driver).Id, id) is { } r ? Results.Ok(r) : Results.NotFound(new { error = "Чек ще не сформований." }));
api.MapPost("/sessions/{id:long}/pay", (HttpContext c, long id, PayRequest r) =>
{
    var user = Auth(c, Roles.Driver);
    var outcome = Svc<IBillingService>(c).Pay(user.Id, id, r.Method, r.SimulateFailure);
    if (outcome.Success)
    {
        Svc<IBookingAccess>(c).CompleteExit(id);
        return Results.Ok(outcome);
    }

    return Results.Json(outcome, statusCode: 402);
});

// ---- Адміністратор (IFacilityReport + керування місцями) ----
api.MapGet("/admin/dashboard", (HttpContext c) => { Auth(c, Roles.Admin); return Results.Ok(Svc<IFacilityReport>(c).GetDashboard()); });
api.MapGet("/admin/bookings", (HttpContext c) =>
{
    Auth(c, Roles.Admin);
    var now = Svc<IClock>(c).UtcNow;
    return Results.Ok(Svc<IDataAccess>(c).GetBookingMetas(now.AddDays(-7), now.AddDays(1)).Select(m => new { m.BookingId, m.SpotNumber, m.CreatedAt, m.ExpiresAt, State = m.State.ToString() }));
});
api.MapGet("/admin/sessions", (HttpContext c) =>
{
    Auth(c, Roles.Admin);
    var now = Svc<IClock>(c).UtcNow;
    return Results.Ok(Svc<IDataAccess>(c).GetSessions(now.AddDays(-7), now.AddDays(1)).Select(s => new { s.Id, s.SpotNumber, s.StartedAt, s.EndedAt, State = s.State.ToString(), s.Minutes, s.Amount }));
});
api.MapGet("/admin/notifications", (HttpContext c) => { Auth(c, Roles.Admin); return Results.Ok(Svc<IDataAccess>(c).GetNotifications(50)); });
api.MapGet("/admin/events", (HttpContext c) => { Auth(c, Roles.Admin); return Results.Ok(Svc<IDataAccess>(c).GetIntegrationEvents(50)); });
api.MapPost("/admin/spots/{number}/maintenance", (HttpContext c, string number, MaintenanceRequest r) =>
{
    Auth(c, Roles.Admin);
    var parking = Svc<IParkingQuery>(c);
    if (r.Enable) parking.StartMaintenance(number); else parking.FinishMaintenance(number);
    return Results.Ok(parking.GetSpot(number));
});
api.MapPost("/admin/release-expired", (HttpContext c) => { Auth(c, Roles.Admin); return Results.Ok(new { released = Svc<IBookingAccess>(c).ReleaseExpired() }); });
api.MapPost("/admin/scan-qr", (HttpContext c, ScanRequest r) => { Auth(c, Roles.Admin); return Results.Ok(Svc<IBookingAccess>(c).EnterByQr(r.Qr)); });

// ---- Власник ----
api.MapGet("/owner/report", (HttpContext c, string? from, string? to) =>
{
    Auth(c, Roles.Owner, Roles.Admin);
    var now = Svc<IClock>(c).UtcNow;
    return Results.Ok(Svc<IFacilityReport>(c).GetOwnerReport(Parse(from, now.Date.AddDays(-30)), Parse(to, now.AddDays(1))));
});
api.MapGet("/owner/tariff", (HttpContext c) => { Auth(c, Roles.Owner, Roles.Admin); return Results.Ok(new { hourlyRate = Svc<IFacilityReport>(c).GetTariff() }); });
api.MapPut("/owner/tariff", (HttpContext c, TariffRequest r) =>
{
    Auth(c, Roles.Owner);
    Svc<IFacilityReport>(c).SetTariff(r.HourlyRate);
    return Results.Ok(new { hourlyRate = r.HourlyRate });
});
api.MapGet("/owner/payments.csv", (HttpContext c, string? from, string? to) =>
{
    Auth(c, Roles.Owner);
    var now = Svc<IClock>(c).UtcNow;
    var csv = Svc<IFacilityReport>(c).ExportPaymentsCsv(Parse(from, now.Date.AddDays(-30)), Parse(to, now.AddDays(1)));
    return Results.Text(csv, "text/csv; charset=utf-8");
});

// ---- Панель симуляторів (демо) ----
api.MapGet("/sim", (HttpContext c) =>
{
    Auth(c, Roles.Admin);
    var sim = Svc<SimulationState>(c);
    var clock = Svc<IClock>(c);
    return Results.Ok(new { sim.PaymentMode, sim.BarrierFault, sim.NotifierFault, now = clock.UtcNow, offsetMinutes = clock.Offset.TotalMinutes });
});
api.MapPost("/sim/sensor", (HttpContext c, SensorRequest r) =>
{
    Auth(c, Roles.Admin);
    Svc<ISensorGateway>(c).SetOccupied(r.Spot, r.Occupied);
    return Results.Ok(Svc<IParkingQuery>(c).GetSpot(r.Spot));
});
api.MapPost("/sim/payment", (HttpContext c, ModeRequest r) =>
{
    Auth(c, Roles.Admin);
    Svc<SimulationState>(c).PaymentMode = r.Mode == "decline" ? "decline" : "approve";
    return Results.NoContent();
});
api.MapPost("/sim/barrier", (HttpContext c, FaultRequest r) => { Auth(c, Roles.Admin); Svc<SimulationState>(c).BarrierFault = r.Fault; return Results.NoContent(); });
api.MapPost("/sim/notifier", (HttpContext c, FaultRequest r) => { Auth(c, Roles.Admin); Svc<SimulationState>(c).NotifierFault = r.Fault; return Results.NoContent(); });
api.MapPost("/sim/clock", (HttpContext c, ClockRequest r) =>
{
    Auth(c, Roles.Admin);
    var clock = Svc<IClock>(c);
    if (r.Reset) clock.Reset(); else clock.Advance(TimeSpan.FromMinutes(r.AdvanceMinutes));
    Svc<IBookingAccess>(c).ReleaseExpired();
    return Results.Ok(new { now = clock.UtcNow, offsetMinutes = clock.Offset.TotalMinutes });
});

app.Run();

public record LoginRequest(string Login, string Password);
public record BookRequest(string Spot);
public record PayRequest(string Method, bool SimulateFailure = false);
public record MaintenanceRequest(bool Enable);
public record ScanRequest(string Qr);
public record TariffRequest(decimal HourlyRate);
public record SensorRequest(string Spot, bool Occupied);
public record ModeRequest(string Mode);
public record FaultRequest(bool Fault);
public record ClockRequest(int AdvanceMinutes = 0, bool Reset = false);

/// <summary>Фонове автозвільнення прострочених броней (PLTSP-7).</summary>
public class BookingExpiryWorker : BackgroundService
{
    private readonly IServiceProvider _services;

    public BookingExpiryWorker(IServiceProvider services) => _services = services;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            var gate = _services.GetRequiredService<RequestGate>().Semaphore;
            await gate.WaitAsync(stoppingToken);
            try
            {
                _services.GetRequiredService<IBookingAccess>().ReleaseExpired();
            }
            finally
            {
                gate.Release();
            }
        }
    }
}

public partial class Program;
