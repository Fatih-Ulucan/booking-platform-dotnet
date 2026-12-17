using VillaMagnesia.Domain.Enums;

namespace VillaMagnesia.Domain.Entities;

public sealed class Booking
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string GuestFullName { get; set; } = string.Empty;
    public string GuestEmail { get; set; } = string.Empty;
    public string GuestPhone { get; set; } = string.Empty;
    public int GuestsCount { get; set; }
    public DateOnly CheckIn { get; set; }
    public DateOnly CheckOut { get; set; }
    public int Nights { get; set; }
    public decimal AccommodationTotal { get; set; }
    public decimal CleaningFee { get; set; }
    public decimal GrandTotalBeforeDeposit { get; set; }
    public decimal Deposit20Percent { get; set; }
    public decimal RemainingBalance { get; set; }
    public decimal SecurityDeposit { get; set; } = 7500m;
    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    public bool RulesAccepted { get; set; }
    public LanguageCode Language { get; set; } = LanguageCode.Tr;
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}