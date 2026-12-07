using ParkingTracker.Api.Data;
using ParkingTracker.Api.Integration;

namespace ParkingTracker.Api.Modules;

public class BookingAccessModule : IBookingAccess
{
    private readonly IDataAccess _data;
    private readonly BookingService _core;
    private readonly IParkingQuery _parking;
    private readonly IBarrierController _barrier;
    private readonly IQrCodeGenerator _qr;
    private readonly INotificationAdapter _notifier;
    private readonly IClock _clock;

    public BookingAccessModule(IDataAccess data, BookingService core, IParkingQuery parking, IBarrierController barrier,
        IQrCodeGenerator qr, INotificationAdapter notifier, IClock clock)
    {
        _data = data;
        _core = core;
        _parking = parking;
        _barrier = barrier;
        _qr = qr;
        _notifier = notifier;
        _clock = clock;
    }

    public BookingView Book(long userId, string spot)
    {
        ReleaseExpired();
        if (_data.GetActiveBookingMeta(userId) is not null || _data.GetOpenSession(userId) is not null)
        {
            throw new ValidationException("У вас уже є активне бронювання або паркувальна сесія.");
        }

        var now = _clock.UtcNow;
        var booking = _core.BookSpot(spot, now); // правила місця + збереження броні в ядрі
        var payload = _qr.NewPayload(spot, userId);
        var meta = new BookingMeta(booking.Id, userId, spot, payload, booking.CreatedAt, booking.ExpiresAt, BookingState.Active);
        _data.AddBookingMeta(meta);
        Notify(userId, "Місце заброньовано", $"Місце {spot} заброньовано на 15 хвилин. Встигніть дістатися до завершення таймера.");
        return ToView(meta);
    }

    public void CancelBooking(long userId)
    {
        var meta = _data.GetActiveBookingMeta(userId) ?? throw new ValidationException("Активного бронювання немає.");
        ReleaseSpotReservation(meta);
        _data.SetBookingState(meta.BookingId, BookingState.Cancelled);
    }

    public DriverState GetState(long userId)
    {
        ReleaseExpired();
        var points = _data.GetUser(userId)?.Points ?? 0;
        var booking = _data.GetActiveBookingMeta(userId);
        var session = _data.GetOpenSession(userId);
        var last = _data.GetLatestBookingMeta(userId);
        var lastView = last is { State: BookingState.Expired or BookingState.Cancelled } ? ToView(last) : null;

        if (session is not null)
        {
            return new DriverState(session.State == SessionState.Active ? "session" : "pending_payment",
                null, ToView(session), null, points);
        }

        return booking is not null
            ? new DriverState("booking", ToView(booking), null, null, points)
            : new DriverState("none", null, null, lastView, points);
    }

    public SessionView Enter(long userId)
    {
        ReleaseExpired();
        var meta = _data.GetActiveBookingMeta(userId) ?? throw new ValidationException("Активного бронювання немає.");
        return EnterByMeta(meta);
    }

    public SessionView EnterByQr(string qr)
    {
        ReleaseExpired();
        var meta = _data.GetActiveBookingMetaByQr(qr) ?? throw new ValidationException("QR-код недійсний або бронювання завершилось.");
        return EnterByMeta(meta);
    }

    public SessionView FinishSession(long userId)
    {
        var session = _data.GetOpenSession(userId);
        if (session is not { State: SessionState.Active })
        {
            throw new ValidationException("Активної паркувальної сесії немає.");
        }

        var now = _clock.UtcNow;
        var minutes = Math.Clamp((int)Math.Ceiling((now - session.StartedAt).TotalMinutes), 1, ParkingFee.MaxDurationMinutes);
        var amount = ParkingFee.Calculate(minutes, session.Rate);
        var finished = session with { EndedAt = now, State = SessionState.PendingPayment, Minutes = minutes, Amount = amount };
        _data.UpdateSession(finished);
        return ToView(finished);
    }

    /// <summary>Після успішної оплати: відкриває шлагбаум на виїзді та звільняє місце.</summary>
    public void CompleteExit(long sessionId)
    {
        var session = _data.GetSession(sessionId) ?? throw new ValidationException("Сесію не знайдено.");
        _barrier.Open("exit", $"виїзд з місця {session.SpotNumber}");
        _parking.MarkFree(session.SpotNumber);
    }

    public int ReleaseExpired()
    {
        var now = _clock.UtcNow;
        var expired = _data.GetBookingMetas(DateTime.MinValue, now.AddTicks(1))
            .Where(m => m.State == BookingState.Active && !BookingTimer.IsActive(m.CreatedAt, now))
            .ToList();
        var released = _core.ReleaseExpired(now);
        foreach (var m in expired)
        {
            _data.SetBookingState(m.BookingId, BookingState.Expired);
            Notify(m.UserId, "Бронювання знято", $"Час бронювання місця {m.SpotNumber} минув. Місце знову доступне.");
        }

        return released;
    }

    private SessionView EnterByMeta(BookingMeta meta)
    {
        if (!_barrier.Open("entry", $"в'їзд за QR, місце {meta.SpotNumber}"))
        {
            throw new ValidationException("Шлагбаум на в'їзді недоступний. Зверніться до адміністратора.");
        }

        ReleaseSpotReservation(meta, deleteOnly: true);
        _parking.MarkOccupied(meta.SpotNumber);
        _data.SetBookingState(meta.BookingId, BookingState.Used);
        var session = _data.AddSession(meta.UserId, meta.SpotNumber, _clock.UtcNow, DefaultRate());
        return ToView(session);
    }

    /// <summary>Знімає бронь у ядрі. Для заїзду місце одразу стає зайнятим, тому статус тут не змінюється.</summary>
    private void ReleaseSpotReservation(BookingMeta meta, bool deleteOnly = false)
    {
        var spot = _data.GetSpot(meta.SpotNumber);
        if (!deleteOnly && spot is { Status: SpotStatus.Reserved })
        {
            spot.ReleaseExpiredReservation();
            _data.UpdateSpot(spot);
        }

        DeleteCoreBooking(meta.BookingId);
    }

    private void DeleteCoreBooking(long bookingId) => _data.DeleteBooking(bookingId);

    private decimal DefaultRate() => decimal.Parse(_data.GetSetting("HourlyRate") ?? "40", System.Globalization.CultureInfo.InvariantCulture);

    private void Notify(long userId, string subject, string message)
    {
        var email = _data.GetUser(userId)?.Email;
        if (email is not null)
        {
            _notifier.Send(userId, email, subject, message);
        }
    }

    private BookingView ToView(BookingMeta m)
    {
        var remaining = (int)Math.Ceiling(Math.Max(0, (m.ExpiresAt - _clock.UtcNow).TotalSeconds));
        return new BookingView(m.BookingId, m.SpotNumber, m.CreatedAt, m.ExpiresAt, m.State == BookingState.Active ? remaining : 0,
            m.State.ToString(), m.QrPayload, _qr.RenderSvg(m.QrPayload));
    }

    private SessionView ToView(ParkingSession s)
    {
        var end = s.EndedAt ?? _clock.UtcNow;
        var elapsed = (int)Math.Max(0, (end - s.StartedAt).TotalMinutes);
        var current = s.State == SessionState.Active
            ? ParkingFee.Calculate(Math.Clamp(Math.Max(elapsed, 1), 1, ParkingFee.MaxDurationMinutes), s.Rate)
            : s.Amount;
        return new SessionView(s.Id, s.SpotNumber, s.StartedAt, s.EndedAt, s.State.ToString(), s.Rate, s.Amount, s.Minutes, elapsed, current, (int)Math.Max(0, (end - s.StartedAt).TotalSeconds));
    }
}

