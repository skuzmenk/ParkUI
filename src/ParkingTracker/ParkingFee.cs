namespace ParkingTracker;

/// <summary>Розрахунок вартості паркування (PLTSP-8). Лише decimal, без побічних ефектів.</summary>
public static class ParkingFee
{
    public const int MaxDurationMinutes = 1440;

    /// <summary>Вартість = кількість розпочатих годин × тариф за годину.</summary>
    public static decimal Calculate(int durationMinutes, decimal hourlyRate)
    {
        if (durationMinutes < 0)
        {
            throw new ValidationException("Тривалість паркування не може бути від'ємною.");
        }

        if (durationMinutes > MaxDurationMinutes)
        {
            throw new ValidationException("Перевищено максимальну тривалість паркувальної сесії (24 години).");
        }

        if (hourlyRate <= 0m)
        {
            throw new ValidationException("Тариф має бути більшим за нуль.");
        }

        var startedHours = (durationMinutes + 59) / 60;
        return startedHours * hourlyRate;
    }
}
