using VillaMagnesia.Domain.Enums;

namespace VillaMagnesia.Application.DTOs;

public sealed record QuoteRequestDto(
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal? SecurityDeposit = null
);

public sealed record QuoteResponseDto(
    int Nights,
    decimal AccommodationTotal,
    decimal CleaningFee,
    decimal GrandTotalBeforeDeposit,
    decimal Deposit20Percent,
    decimal RemainingBalance,
    decimal SecurityDeposit
);

public sealed record CreateBookingRequestDto(
    string GuestFullName,
    string GuestEmail,
    string GuestPhone,
    int GuestsCount,
    DateOnly CheckIn,
    DateOnly CheckOut,
    bool RulesAccepted,
    LanguageCode Language = LanguageCode.Tr,
    string? Notes = null
);

public sealed record BookingSummaryDto(
    Guid Id,
    string GuestFullName,
    string GuestEmail,
    string GuestPhone,
    int GuestsCount,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int Nights,
    decimal AccommodationTotal,
    decimal CleaningFee,
    decimal GrandTotalBeforeDeposit,
    decimal Deposit20Percent,
    decimal RemainingBalance,
    decimal SecurityDeposit,
    BookingStatus Status,
    string? Notes,
    DateTimeOffset CreatedAt
);

public sealed record UpdateBookingStatusDto(
    BookingStatus Status
);

public sealed record CreateBlockedDateDto(
    DateOnly StartDate,
    DateOnly EndDate,
    string? Reason = null
);