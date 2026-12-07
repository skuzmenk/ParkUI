using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using ParkingTracker.Api;
using ParkingTracker.Api.Data;
using ParkingTracker.Api.Gateway;
using ParkingTracker.Api.Integration;
using ParkingTracker.Api.Modules;
using Xunit;

namespace ParkingTracker.Api.Tests;

/// <summary>Інтеграційні тести розширеного прототипу: модулі + симулятори + SQLite in-memory.</summary>
public class ApiFlowTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly ServiceProvider _sp;
    private readonly long _driver;

    public ApiFlowTests()
    {
        _conn.Open();
        _sp = new ServiceCollection().AddParkUi(_conn).BuildServiceProvider();
        DbSeeder.Seed(Get<IDataAccess>(), Get<ISensorGateway>());
        _driver = Get<IDataAccess>().GetUserByLogin("driver")!.Id;
    }

    public void Dispose()
    {
        _sp.Dispose();
        _conn.Dispose();
    }

    private T Get<T>() where T : notnull => _sp.GetRequiredService<T>();

    [Fact]
    public void Seed_CreatesSpotsUsersAndTariff()
    {
        Assert.Equal(20, Get<IParkingQuery>().GetSpots(false).Count);
        Assert.All(Get<IParkingQuery>().GetSpots(true), s => Assert.Equal("Ev", s.Type));
        Assert.Equal(40m, Get<IBillingService>().GetHourlyRate());
        Assert.NotNull(Get<IDataAccess>().GetUserByLogin("OWNER"));
    }

    [Fact]
    public void Login_ChecksPassword()
    {
        var auth = Get<AuthService>();
        var ok = auth.Login("admin", "admin123");
        Assert.Equal(Roles.Admin, ok.Role);
        Assert.Equal("admin", auth.Authenticate(ok.Token)!.Login);
        Assert.Equal(401, Assert.Throws<ApiException>(() => auth.Login("admin", "bad")).Status);
    }

    [Fact]
    public void Book_ReservesSpotAndCreatesQr()
    {
        var booking = Get<IBookingAccess>().Book(_driver, "A-12");
        Assert.InRange(booking.RemainingSeconds, 15 * 60 - 5, 15 * 60);
        Assert.Contains("<svg", booking.QrSvg);
        Assert.Equal("Reserved", Get<IParkingQuery>().GetSpot("A-12")!.Status);
        Assert.Equal("booking", Get<IBookingAccess>().GetState(_driver).Kind);
    }

    [Fact]
    public void Book_OccupiedSpot_IsRejected() =>
        Assert.Throws<ValidationException>(() => Get<IBookingAccess>().Book(_driver, "A-14"));

    [Fact]
    public void Book_SecondTime_IsRejected()
    {
        Get<IBookingAccess>().Book(_driver, "A-12");
        Assert.Throws<ValidationException>(() => Get<IBookingAccess>().Book(_driver, "A-13"));
    }

    [Fact]
    public void Booking_ExpiresAfter15Minutes_AndNotifiesDriver()
    {
        Get<IBookingAccess>().Book(_driver, "A-12");
        Get<IClock>().Advance(TimeSpan.FromMinutes(16));

        var state = Get<IBookingAccess>().GetState(_driver);

        Assert.Equal("none", state.Kind);
        Assert.Equal("Expired", state.LastBooking!.State);
        Assert.Equal("Free", Get<IParkingQuery>().GetSpot("A-12")!.Status);
        Assert.Contains(Get<IDataAccess>().GetNotifications(10), n => n.Subject == "Бронювання знято");
    }

    [Fact]
    public void FullFlow_Book_Enter_Finish_Pay_Exit()
    {
        var access = Get<IBookingAccess>();
        access.Book(_driver, "B-07");
        var session = access.Enter(_driver);
        Assert.Equal("Occupied", Get<IParkingQuery>().GetSpot("B-07")!.Status);

        Get<IClock>().Advance(TimeSpan.FromMinutes(90));
        var pending = access.FinishSession(_driver);
        Assert.InRange(pending.Minutes, 90, 91);
        Assert.Equal(80m, pending.Amount); // 2 розпочаті години × 40 ₴ (правило ядра ParkingFee)

        var outcome = Get<IBillingService>().Pay(_driver, session.Id, "ApplePay", false);
        Assert.True(outcome.Success);
        access.CompleteExit(session.Id);

        Assert.Equal("Free", Get<IParkingQuery>().GetSpot("B-07")!.Status);
        Assert.Equal("none", access.GetState(_driver).Kind);
        Assert.Equal(8, Get<IDataAccess>().GetUser(_driver)!.Points);
        Assert.NotNull(Get<IBillingService>().GetReceipt(_driver, session.Id));
    }

    [Fact]
    public void Payment_Declined_KeepsSessionPending_ThenRetrySucceeds()
    {
        var access = Get<IBookingAccess>();
        access.Book(_driver, "B-07");
        var session = access.Enter(_driver);
        access.FinishSession(_driver);

        var failed = Get<IBillingService>().Pay(_driver, session.Id, "GooglePay", true);
        Assert.False(failed.Success);
        Assert.Equal("pending_payment", access.GetState(_driver).Kind);
        Assert.Null(Get<IBillingService>().GetReceipt(_driver, session.Id));

        Get<SimulationState>().PaymentMode = "decline";
        Assert.False(Get<IBillingService>().Pay(_driver, session.Id, "GooglePay", false).Success);
        Get<SimulationState>().PaymentMode = "approve";
        Assert.True(Get<IBillingService>().Pay(_driver, session.Id, "GooglePay", false).Success);
    }

    [Fact]
    public void Barrier_Fault_BlocksEntry()
    {
        Get<IBookingAccess>().Book(_driver, "B-07");
        Get<SimulationState>().BarrierFault = true;
        Assert.Throws<ValidationException>(() => Get<IBookingAccess>().Enter(_driver));
        Assert.Equal("booking", Get<IBookingAccess>().GetState(_driver).Kind);
    }

    [Fact]
    public void Sensor_UnauthorizedParking_MarksFree_SpotOccupied()
    {
        Get<ISensorGateway>().SetOccupied("B-09", true);
        Assert.Equal("Occupied", Get<IParkingQuery>().GetSpot("B-09")!.Status);
        Get<ISensorGateway>().SetOccupied("B-09", false);
        Assert.Equal("Free", Get<IParkingQuery>().GetSpot("B-09")!.Status);
    }

    [Fact]
    public void Maintenance_BlocksBooking_AndCanBeFinished()
    {
        var parking = Get<IParkingQuery>();
        parking.StartMaintenance("B-10");
        Assert.Throws<ValidationException>(() => Get<IBookingAccess>().Book(_driver, "B-10"));
        parking.FinishMaintenance("B-10");
        Assert.Equal("Free", parking.GetSpot("B-10")!.Status);
    }

    [Fact]
    public void OwnerReport_SumsRevenue_AndUsesCache()
    {
        var access = Get<IBookingAccess>();
        access.Book(_driver, "B-07");
        var session = access.Enter(_driver);
        access.FinishSession(_driver);
        Get<IBillingService>().Pay(_driver, session.Id, "ApplePay", false);

        var now = Get<IClock>().UtcNow;
        var report = Get<IFacilityReport>().GetOwnerReport(now.AddDays(-1), now.AddDays(1));
        Assert.Equal(40m, report.Revenue);
        Assert.False(report.FromCache);
        Assert.True(Get<IFacilityReport>().GetOwnerReport(now.AddDays(-1), now.AddDays(1)).FromCache);
        Assert.Contains("ApplePay", Get<IFacilityReport>().ExportPaymentsCsv(now.AddDays(-1), now.AddDays(1)));
    }

    [Fact]
    public void Tariff_CanBeChanged_AndValidated()
    {
        Get<IFacilityReport>().SetTariff(55m);
        Assert.Equal(55m, Get<IBillingService>().GetHourlyRate());
        Assert.Throws<ValidationException>(() => Get<IFacilityReport>().SetTariff(0m));
    }
}
