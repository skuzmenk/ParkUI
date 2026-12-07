using Microsoft.Data.Sqlite;

namespace ParkingTracker.Tests;

/// <summary>Фікстура інтеграційних тестів: нова БД у пам'яті на кожен тест, з'єднання закривається в Dispose.</summary>
public abstract class RepositoryTestBase : IDisposable
{
    protected readonly DateTime T0 = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);
    protected readonly SqliteConnection Connection;
    protected readonly ParkingRepository Repository;

    protected RepositoryTestBase()
    {
        Connection = new SqliteConnection("Data Source=:memory:");
        Connection.Open();
        Repository = new ParkingRepository(Connection);
    }

    public void Dispose()
    {
        Connection.Close();
        Connection.Dispose();
        GC.SuppressFinalize(this);
    }
}
