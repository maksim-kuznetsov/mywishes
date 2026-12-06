namespace MyWishes.Api.Domain;

public enum OccasionType
{
    Birthday,
    NewYear,
    Wedding,
    Custom
}

public enum Visibility
{
    /// <summary>Доступ по ссылке, поисковикам закрыт (значение по умолчанию).</summary>
    Unlisted,

    /// <summary>Разрешена индексация поисковыми системами.</summary>
    Public
}

public enum Priority
{
    Low,
    Medium,
    High,
    MustHave
}

public enum ReservationStatus
{
    Reserved,
    Purchased
}
