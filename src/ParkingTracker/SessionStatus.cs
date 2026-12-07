namespace ParkingTracker;

/// <summary>Стан оплаченого часу паркувальної сесії (PLTSP-9).</summary>
public enum SessionStatus
{
    /// <summary>Залишок більше порогу сповіщення.</summary>
    Normal,

    /// <summary>Залишилось не більше 5 хвилин, але час ще не вичерпано.</summary>
    Warning,

    /// <summary>Оплачений час вичерпано.</summary>
    Expired
}
