using Microsoft.Data.Sqlite;
using ParkingTracker.Api.Data;
using ParkingTracker.Api.Gateway;
using ParkingTracker.Api.Integration;
using ParkingTracker.Api.Modules;

namespace ParkingTracker.Api;

/// <summary>Композиція залежностей: рівень даних, інтеграційний рівень, модулі бізнес-логіки, шлюз.</summary>
public static class Composition
{
    public static IServiceCollection AddParkUi(this IServiceCollection s, SqliteConnection connection)
    {
        // Рівень даних
        s.AddSingleton(connection);
        s.AddSingleton(_ => new ParkingRepository(connection));
        s.AddSingleton<IDataAccess>(p => new SqliteDataAccess(connection, p.GetRequiredService<ParkingRepository>()));
        s.AddSingleton(p => new BookingService(p.GetRequiredService<ParkingRepository>()));

        // Інтеграційний рівень (симулятори)
        s.AddSingleton<IClock, SimulatedClock>();
        s.AddSingleton<SimulationState>();
        s.AddSingleton<ISensorGateway, SensorSimulator>();
        s.AddSingleton<IBarrierController, BarrierSimulator>();
        s.AddSingleton<IPaymentGateway, PaymentGatewaySimulator>();
        s.AddSingleton<INotificationAdapter, GmailNotificationSimulator>();
        s.AddSingleton<IMapsAdapter, GoogleMapsSimulator>();
        s.AddSingleton<IQrCodeGenerator, QrCodeSimulator>();

        // Рівень бізнес-логіки
        s.AddSingleton<IParkingQuery, ParkingQueryModule>();
        s.AddSingleton<IBookingAccess, BookingAccessModule>();
        s.AddSingleton<IBillingService, BillingModule>();
        s.AddSingleton<IFacilityReport, FacilityReportModule>();

        // API Gateway
        s.AddSingleton<AuthService>();
        s.AddSingleton<RequestGate>();
        return s;
    }
}
