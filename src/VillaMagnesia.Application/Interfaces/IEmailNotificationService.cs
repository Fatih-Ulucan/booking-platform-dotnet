using VillaMagnesia.Domain.Entities;

namespace VillaMagnesia.Application.Interfaces;

public interface IEmailNotificationService
{
    Task SendBookingReceivedEmailsAsync(Booking booking, CancellationToken ct = default);
    Task SendBookingConfirmedEmailAsync(Booking booking, CancellationToken ct = default);
}