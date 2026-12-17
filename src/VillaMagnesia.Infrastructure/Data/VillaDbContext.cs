using Microsoft.EntityFrameworkCore;
using VillaMagnesia.Domain.Entities;

namespace VillaMagnesia.Infrastructure.Data;

public sealed class VillaDbContext : DbContext
{
    public VillaDbContext(DbContextOptions<VillaDbContext> options) : base(options)
    {
    }

    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BlockedDate> BlockedDates => Set<BlockedDate>();
    public DbSet<VillaPricingRule> PricingRules => Set<VillaPricingRule>();
    public DbSet<EmailLog> EmailLogs => Set<EmailLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Booking>(entity =>
        {
            entity.ToTable("bookings");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.GuestFullName).HasColumnName("guest_full_name").IsRequired();
            entity.Property(x => x.GuestEmail).HasColumnName("guest_email").IsRequired();
            entity.Property(x => x.GuestPhone).HasColumnName("guest_phone").IsRequired();
            entity.Property(x => x.GuestsCount).HasColumnName("guests_count");
            entity.Property(x => x.CheckIn).HasColumnName("check_in");
            entity.Property(x => x.CheckOut).HasColumnName("check_out");
            entity.Property(x => x.Nights).HasColumnName("nights");
            entity.Property(x => x.AccommodationTotal).HasColumnName("accommodation_total").HasColumnType("numeric(12,2)");
            entity.Property(x => x.CleaningFee).HasColumnName("cleaning_fee").HasColumnType("numeric(12,2)");
            entity.Property(x => x.GrandTotalBeforeDeposit).HasColumnName("grand_total_before_deposit").HasColumnType("numeric(12,2)");
            entity.Property(x => x.Deposit20Percent).HasColumnName("deposit_20_percent").HasColumnType("numeric(12,2)");
            entity.Property(x => x.RemainingBalance).HasColumnName("remaining_balance").HasColumnType("numeric(12,2)");
            entity.Property(x => x.SecurityDeposit).HasColumnName("security_deposit").HasColumnType("numeric(12,2)");
            entity.Property(x => x.Status).HasColumnName("status").HasConversion<string>();
            entity.Property(x => x.RulesAccepted).HasColumnName("rules_accepted");
            entity.Property(x => x.Language).HasColumnName("language_code").HasConversion<string>();
            entity.Property(x => x.Notes).HasColumnName("notes");
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<BlockedDate>(entity =>
        {
            entity.ToTable("blocked_dates");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.StartDate).HasColumnName("start_date");
            entity.Property(x => x.EndDate).HasColumnName("end_date");
            entity.Property(x => x.Reason).HasColumnName("reason");
            entity.Property(x => x.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<EmailLog>(entity =>
        {
            entity.ToTable("email_logs");
            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.BookingId).HasColumnName("booking_id");
            entity.Property(x => x.Recipient).HasColumnName("recipient").IsRequired();
            entity.Property(x => x.TemplateKey).HasColumnName("template_key").IsRequired();
            entity.Property(x => x.SentOk).HasColumnName("sent_ok");
            entity.Property(x => x.ProviderResponse).HasColumnName("provider_response");
            entity.Property(x => x.SentAt).HasColumnName("sent_at");
        });

        modelBuilder.Entity<VillaPricingRule>(entity =>
        {
            entity.ToTable("pricing_rules");
            entity.HasKey(x => x.Id);
        });
    }
}
