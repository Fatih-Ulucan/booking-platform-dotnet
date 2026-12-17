using VillaMagnesia.Domain.Entities;
using VillaMagnesia.Domain.Enums;

namespace VillaMagnesia.Application.Interfaces;

public interface IBookingRepository
{
    Task<bool> HasDateConflictAsync(DateOnly checkIn, DateOnly checkOut, CancellationToken ct = default);
    Task<Booking> AddBookingAsync(Booking booking, CancellationToken ct = default);
    Task<IReadOnlyList<Booking>> GetAllBookingsAsync(CancellationToken ct = default);
    Task<Booking?> GetBookingByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> UpdateStatusAsync(Guid id, BookingStatus status, CancellationToken ct = default);
    Task<IReadOnlyList<BlockedDate>> GetBlockedDatesAsync(CancellationToken ct = default);
    Task<BlockedDate> AddBlockedDateAsync(BlockedDate blockedDate, CancellationToken ct = default);
    Task AddEmailLogAsync(EmailLog log, CancellationToken ct = default);
}