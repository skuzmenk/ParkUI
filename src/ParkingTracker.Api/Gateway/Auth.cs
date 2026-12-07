using System.Security.Cryptography;
using ParkingTracker.Api.Data;
using ParkingTracker.Api.Integration;

namespace ParkingTracker.Api.Gateway;

public class ApiException : Exception
{
    public ApiException(int status, string message) : base(message) => Status = status;
    public int Status { get; }
}

public record LoginResult(string Token, long UserId, string Login, string FullName, string Role, string Email);

/// <summary>Автентифікація логін/пароль (PBKDF2) з токенами сесій у SQLite.</summary>
public class AuthService
{
    private readonly IDataAccess _data;
    private readonly IClock _clock;

    public AuthService(IDataAccess data, IClock clock)
    {
        _data = data;
        _clock = clock;
    }

    public LoginResult Login(string login, string password)
    {
        var user = _data.GetUserByLogin(login ?? "");
        if (user is null || !Passwords.Verify(password ?? "", user.PasswordHash, user.Salt))
        {
            throw new ApiException(401, "Невірний логін або пароль.");
        }

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        _data.AddToken(token, user.Id, _clock.UtcNow);
        return new LoginResult(token, user.Id, user.Login, user.FullName, user.Role, user.Email);
    }

    public UserRecord? Authenticate(string? token) => string.IsNullOrEmpty(token) ? null : _data.GetUserByToken(token);

    public void Logout(string token) => _data.DeleteToken(token);
}

/// <summary>Усі запити обробляються послідовно: одне спільне SQLite-підключення.</summary>
public class RequestGate
{
    public SemaphoreSlim Semaphore { get; } = new(1, 1);
}
