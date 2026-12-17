namespace VillaMagnesia.Domain.Entities;

public sealed class VillaPricingRule
{
    public int Id { get; set; }
    public int Month { get; set; } // 3 = March ... 10 = October
    public decimal NightlyRate { get; set; }
    public decimal ShortStayCleaningFee { get; set; } = 8000m; // For 1 or 2 nights
    public decimal StandardSecurityDeposit { get; set; } = 7500m;
    public decimal DepositPercentage { get; set; } = 0.20m; // 20% advance deposit
}