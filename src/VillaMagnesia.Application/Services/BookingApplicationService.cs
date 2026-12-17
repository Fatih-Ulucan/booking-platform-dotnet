using VillaMagnesia.Application.DTOs;
using VillaMagnesia.Application.Interfaces;
using VillaMagnesia.Domain.Entities;
using VillaMagnesia.Domain.Enums;
using VillaMagnesia.Domain.Services;

namespace VillaMagnesia.Application.Services;

public sealed class BookingApplicationService
{
    private readonly BookingPriceCalculator _calculator;
    private readonly IBookingRepository _repository;
    private readonly IEmailNotificationService _emailService;

    public BookingApplicationService(
        BookingPriceCalculator calculator,
        IBookingRepository repository,
        IEmailNotificationService emailService)
    {
        _calculator = calculator;
        _repository = repository;
        _emailService = emailService;
    }

    public QuoteResponseDto GetQuote(QuoteRequestDto request)
    {
        var breakdown = _calculator.Calculate(
            request.CheckIn,
            request.CheckOut,
            request.SecurityDeposit ?? BookingPriceCalculator.StandardSecurityDeposit);

        return new QuoteResponseDto(
            breakdown.Nights,
            breakdown.AccommodationTotal,
            breakdown.CleaningFee,
            breakdown.GrandTotalBeforeDeposit,
            breakdown.Deposit20Percent,
            breakdown.RemainingBalance,
            breakdown.SecurityDeposit
        );
    }

    public async Task<BookingSummaryDto> CreateBookingAsync(CreateBookingRequestDto request, CancellationToken ct = default)
    {
        if (!request.RulesAccepted)
            throw new InvalidOperationException("Villa kuralları ve kimlik bildirimi şartı kabul edilmelidir.");

        if (request.GuestsCount is < 1 or > BookingPriceCalculator.MaxAdultsWithExtraFee)
            throw new InvalidOperationException("Misafir sayısı 1 ile 8 arasında olmalıdır.");

        var hasConflict = await _repository.HasDateConflictAsync(request.CheckIn, request.CheckOut, ct);
        if (hasConflict)
            throw new InvalidOperationException("Seçilen tarih aralığı dolu veya kapalıdır.");

        var breakdown = _calculator.Calculate(
            request.CheckIn,
            request.CheckOut,
            BookingPriceCalculator.StandardSecurityDeposit,
            request.GuestsCount);

        var booking = new Booking
        {
            GuestFullName = request.GuestFullName.Trim(),
            GuestEmail = request.GuestEmail.Trim(),
            GuestPhone = request.GuestPhone.Trim(),
            GuestsCount = request.GuestsCount,
            CheckIn = request.CheckIn,
            CheckOut = request.CheckOut,
            Nights = breakdown.Nights,
            AccommodationTotal = breakdown.AccommodationTotal,
            CleaningFee = breakdown.CleaningFee,
            GrandTotalBeforeDeposit = breakdown.GrandTotalBeforeDeposit,
            Deposit20Percent = breakdown.Deposit20Percent,
            RemainingBalance = breakdown.RemainingBalance,
            SecurityDeposit = breakdown.SecurityDeposit,
            Status = BookingStatus.Pending,
            RulesAccepted = request.RulesAccepted,
            Language = request.Language,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
        };

        var saved = await _repository.AddBookingAsync(booking, ct);
        await _emailService.SendBookingReceivedEmailsAsync(saved, ct);

        return MapToDto(saved);
    }

    public async Task<IReadOnlyList<BookingSummaryDto>> GetAllBookingsAsync(CancellationToken ct = default)
    {
        var items = await _repository.GetAllBookingsAsync(ct);
        return items.Select(MapToDto).ToList();
    }

    public async Task<BookingSummaryDto?> UpdateStatusAsync(Guid id, BookingStatus newStatus, CancellationToken ct = default)
    {
        var updated = await _repository.UpdateStatusAsync(id, newStatus, ct);
        if (!updated)
            return null;

        var booking = await _repository.GetBookingByIdAsync(id, ct);
        if (booking is null)
            return null;

        if (newStatus == BookingStatus.Confirmed)
        {
            await _emailService.SendBookingConfirmedEmailAsync(booking, ct);
        }

        return MapToDto(booking);
    }

    private static BookingSummaryDto MapToDto(Booking b) => new(
        b.Id,
        b.GuestFullName,
        b.GuestEmail,
        b.GuestPhone,
        b.GuestsCount,
        b.CheckIn,
        b.CheckOut,
        b.Nights,
        b.AccommodationTotal,
        b.CleaningFee,
        b.GrandTotalBeforeDeposit,
        b.Deposit20Percent,
        b.RemainingBalance,
        b.SecurityDeposit,
        b.Status,
        b.Notes,
        b.CreatedAt
    );
}
