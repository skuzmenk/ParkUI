namespace ParkingTracker;

/// <summary>Бізнес-логіка бронювання: правила місця + збереження в репозиторії (PLTSP-7).</summary>
public class BookingService
{
    private readonly ParkingRepository _repository;

    public BookingService(ParkingRepository repository)
    {
        _repository = repository;
    }

    public Booking BookSpot(string spotNumber, DateTime now)
    {
        var spot = _repository.GetSpot(spotNumber)
                   ?? throw new ValidationException("Паркомісце не знайдено.");

        spot.Reserve();
        _repository.UpdateSpot(spot);
        return _repository.AddBooking(spotNumber, now);
    }

    /// <summary>Знімає прострочені броні й повертає місця у статус «Вільне». Повертає кількість звільнених місць.</summary>
    public int ReleaseExpired(DateTime now)
    {
        var released = 0;
        foreach (var booking in _repository.GetBookingsByPeriod(DateTime.MinValue, now.AddTicks(1)))
        {
            if (BookingTimer.IsActive(booking.CreatedAt, now))
            {
                continue;
            }

            var spot = _repository.GetSpot(booking.SpotNumber);
            if (spot is { Status: SpotStatus.Reserved })
            {
                spot.ReleaseExpiredReservation();
                _repository.UpdateSpot(spot);
                released++;
            }

            _repository.DeleteBooking(booking.Id);
        }

        return released;
    }
}
