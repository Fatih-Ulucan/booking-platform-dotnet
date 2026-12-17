namespace VillaMagnesia.Domain.Services;

public sealed record PriceBreakdown(
    int Nights,
    decimal AccommodationTotal,
    decimal CleaningFee,
    decimal GrandTotalBeforeDeposit,
    decimal Deposit20Percent,
    decimal RemainingBalance,
    decimal SecurityDeposit
);

public sealed class BookingPriceCalculator
{
    public const decimal StandardSecurityDeposit = 7500m;
    public const decimal ShortStayCleaningFee = 8000m;
    public const decimal DepositRate = 0.20m;
    public const int StandardMaxAdults = 6;
    public const int MaxAdultsWithExtraFee = 8;
    public const decimal ExtraAdultFee = 3000m;

    private static readonly IReadOnlyDictionary<int, decimal> MonthlyRates = new Dictionary<int, decimal>
    {
        [3] = 8000m,
        [4] = 10000m,
        [5] = 10000m,
        [6] = 12000m,
        [7] = 18000m,
        [8] = 18000m,
        [9] = 15000m,
        [10] = 12000m
    };

    public PriceBreakdown Calculate(
        DateOnly checkIn,
        DateOnly checkOut,
        decimal securityDeposit = StandardSecurityDeposit,
        int guestsCount = StandardMaxAdults)
    {
        if (checkOut <= checkIn)
            throw new ArgumentException("Çıkış tarihi giriş tarihinden sonra olmalıdır.");

        if (guestsCount is < 1 || guestsCount > MaxAdultsWithExtraFee)
            throw new ArgumentOutOfRangeException(nameof(guestsCount), "Misafir sayısı 1 ile 8 arasında olmalıdır.");

        int nights = checkOut.DayNumber - checkIn.DayNumber;
        decimal accommodationTotal = 0m;

        for (var d = checkIn; d < checkOut; d = d.AddDays(1))
        {
            if (!MonthlyRates.TryGetValue(d.Month, out var rate))
                throw new InvalidOperationException($"Seçilen tarih ({d:yyyy-MM-dd}) Mart–Ekim sezon dışı.");

            accommodationTotal += rate;
        }

        int extraAdults = guestsCount > StandardMaxAdults ? guestsCount - StandardMaxAdults : 0;
        decimal extraGuestFee = extraAdults * ExtraAdultFee;
        decimal baseAccommodation = accommodationTotal + extraGuestFee;

        decimal cleaningFee = nights is 1 or 2 ? ShortStayCleaningFee : 0m;
        decimal totalBeforeDeposit = baseAccommodation + cleaningFee;
        decimal deposit20 = Math.Round(baseAccommodation * DepositRate, 2, MidpointRounding.AwayFromZero);
        decimal remaining = Math.Round(totalBeforeDeposit - deposit20, 2, MidpointRounding.AwayFromZero);

        return new PriceBreakdown(
            Nights: nights,
            AccommodationTotal: baseAccommodation,
            CleaningFee: cleaningFee,
            GrandTotalBeforeDeposit: totalBeforeDeposit,
            Deposit20Percent: deposit20,
            RemainingBalance: remaining,
            SecurityDeposit: securityDeposit
        );
    }
}
