using Microsoft.EntityFrameworkCore;
using VillaMagnesia.Application.Interfaces;
using VillaMagnesia.Domain.Entities;
using VillaMagnesia.Domain.Enums;
using VillaMagnesia.Infrastructure.Data;

namespace VillaMagnesia.Infrastructure.Repositories;

public sealed class SupabaseBookingRepository : IBookingRepository
{
    private readonly VillaDbContext _db;

    public SupabaseBookingRepository(VillaDbContext db)
    {
        _db = db;
    }

    public async Task<bool> HasDateConflictAsync(DateOnly checkIn, DateOnly checkOut, CancellationToken ct = default)
    {
        var bookingConflict = await _db.Bookings
            .AnyAsync(b =>
                b.Status == BookingStatus.Confirmed &&
                b.CheckIn < checkOut &&
                b.CheckOut > checkIn, ct);

        if (bookingConflict)
            return true;

        var blockedConflict = await _db.BlockedDates
            .AnyAsync(bd =>
                bd.StartDate < checkOut &&
                bd.EndDate > checkIn, ct);

        return blockedConflict;
    }

    public async Task<Booking> AddBookingAsync(Booking booking, CancellationToken ct = default)
    {
        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync(ct);
        return booking;
    }

    public async Task<IReadOnlyList<Booking>> GetAllBookingsAsync(CancellationToken ct = default)
    {
        return await _db.Bookings
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<Booking?> GetBookingByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
    }

    public async Task<bool> UpdateStatusAsync(Guid id, BookingStatus status, CancellationToken ct = default)
    {
        var entity = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (entity is null)
            return false;

        entity.Status = status;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<BlockedDate>> GetBlockedDatesAsync(CancellationToken ct = default)
    {
        return await _db.BlockedDates
            .OrderBy(b => b.StartDate)
            .ToListAsync(ct);
    }

    public async Task<BlockedDate> AddBlockedDateAsync(BlockedDate blockedDate, CancellationToken ct = default)
    {
        _db.BlockedDates.Add(blockedDate);
        await _db.SaveChangesAsync(ct);
        return blockedDate;
    }

    public async Task AddEmailLogAsync(EmailLog log, CancellationToken ct = default)
    {
        _db.EmailLogs.Add(log);
        await _db.SaveChangesAsync(ct);
    }
}
