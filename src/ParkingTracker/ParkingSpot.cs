namespace ParkingTracker;

/// <summary>Паркомісце: статуси, бронювання та ручна зміна оператором (PLTSP-6, PLTSP-7).</summary>
public class ParkingSpot
{
    public ParkingSpot(string number, SpotType type, SpotStatus status = SpotStatus.Free)
    {
        Number = number;
        Type = type;
        Status = status;
    }

    public string Number { get; }
    public SpotType Type { get; }
    public SpotStatus Status { get; private set; }

    /// <summary>Бронювання вільного місця. Повторна бронь або бронь місця на обслуговуванні заборонені.</summary>
    public void Reserve()
    {
        if (Status == SpotStatus.Maintenance)
        {
            throw new ValidationException("Місце недоступне для бронювання.");
        }

        if (Status != SpotStatus.Free)
        {
            throw new ValidationException("Місце вже заброньоване або зайняте.");
        }

        Status = SpotStatus.Reserved;
    }

    /// <summary>Оператор переводить вільне місце на обслуговування.</summary>
    public void StartMaintenance()
    {
        if (Status is SpotStatus.Reserved or SpotStatus.Occupied)
        {
            throw new ValidationException("Не можна перевести на обслуговування заброньоване або зайняте місце.");
        }

        Status = SpotStatus.Maintenance;
    }

    /// <summary>Оператор повертає місце з обслуговування у вільні.</summary>
    public void FinishMaintenance()
    {
        if (Status != SpotStatus.Maintenance)
        {
            throw new ValidationException("Місце не перебуває на обслуговуванні.");
        }

        Status = SpotStatus.Free;
    }

    /// <summary>Автоскасування броні після 15 хвилин (PLTSP-7, AC 2).</summary>
    public void ReleaseExpiredReservation()
    {
        if (Status == SpotStatus.Reserved)
        {
            Status = SpotStatus.Free;
        }
    }

    /// <summary>Авто в'їхало на місце (QR на в'їзді або датчик): Вільне/Заброньоване → Зайняте.</summary>
    public void Occupy()
    {
        if (Status is SpotStatus.Maintenance or SpotStatus.Occupied)
        {
            throw new ValidationException("Місце недоступне для паркування.");
        }

        Status = SpotStatus.Occupied;
    }

    /// <summary>Авто виїхало: Зайняте → Вільне.</summary>
    public void Vacate()
    {
        if (Status == SpotStatus.Occupied)
        {
            Status = SpotStatus.Free;
        }
    }
}
