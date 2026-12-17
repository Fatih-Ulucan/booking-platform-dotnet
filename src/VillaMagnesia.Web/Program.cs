using Microsoft.EntityFrameworkCore;
using Npgsql;
using VillaMagnesia.Application.DTOs;
using VillaMagnesia.Application.Interfaces;
using VillaMagnesia.Application.Services;
using VillaMagnesia.Domain.Entities;
using VillaMagnesia.Domain.Enums;
using VillaMagnesia.Domain.Services;
using VillaMagnesia.Infrastructure.Data;
using VillaMagnesia.Infrastructure.Email;
using VillaMagnesia.Infrastructure.Repositories;

string[] webRootCandidates =
[
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "wwwroot"),
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "src", "VillaMagnesia.Web", "wwwroot"),
    Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"),
    Path.Combine(Directory.GetCurrentDirectory(), "src", "VillaMagnesia.Web", "wwwroot")
];

var selectedWebRoot = webRootCandidates
    .Select(Path.GetFullPath)
    .FirstOrDefault(p => File.Exists(Path.Combine(p, "index.html")))
    ?? webRootCandidates
        .Select(Path.GetFullPath)
        .FirstOrDefault(Directory.Exists)
    ?? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot"));

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = selectedWebRoot
});

var rawConnectionString =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? builder.Configuration["SUPABASE_DB_CONNECTION"]
    ?? builder.Configuration["DATABASE_URL"]
    ?? string.Empty;

var connectionString = NormalizePostgresConnectionString(rawConnectionString);

var resendSettings = new ResendSettings
{
    ApiKey = builder.Configuration["Resend:ApiKey"]
             ?? builder.Configuration["RESEND_API_KEY"]
             ?? string.Empty,
    FromEmail = builder.Configuration["Resend:FromEmail"]
                ?? builder.Configuration["RESEND_FROM_EMAIL"]
                ?? "onboarding@resend.dev",
    OwnerEmail = builder.Configuration["Resend:OwnerEmail"]
                 ?? "villamagnesi@gmail.com"
};

var adminPassword =
    builder.Configuration["Admin:Password"]
    ?? builder.Configuration["ADMIN_PASSWORD"]
    ?? "Ulucan2027";

builder.Services.AddSingleton(resendSettings);
builder.Services.AddSingleton<BookingPriceCalculator>();
builder.Services.AddHttpClient<IEmailNotificationService, ResendEmailNotificationService>();

if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddDbContext<VillaDbContext>(options =>
        options.UseNpgsql(connectionString));
    builder.Services.AddScoped<IBookingRepository, SupabaseBookingRepository>();
}
else
{
    builder.Services.AddScoped<IBookingRepository, InMemoryBookingRepository>();
}

builder.Services.AddScoped<BookingApplicationService>();

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(connectionString))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetService<VillaDbContext>();
    if (db is not null)
    {
        try
        {
            await db.Database.EnsureCreatedAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DB Init Warning] {ex.Message}");
            try
            {
                await db.Database.MigrateAsync();
            }
            catch (Exception migrateEx)
            {
                Console.WriteLine($"[DB Migrate Warning] {migrateEx.Message}");
            }
        }
    }
}

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/", async (HttpContext ctx, IWebHostEnvironment env) =>
{
    var indexPath = Path.Combine(env.WebRootPath, "index.html");
    if (!File.Exists(indexPath))
        return Results.NotFound($"index.html bulunamadı: {indexPath}");

    ctx.Response.ContentType = "text/html; charset=utf-8";
    await ctx.Response.SendFileAsync(indexPath);
    return Results.Empty;
});

app.MapGet("/admin", async (HttpContext ctx, IWebHostEnvironment env) =>
{
    var adminPath = Path.Combine(env.WebRootPath, "admin.html");
    if (!File.Exists(adminPath))
        return Results.NotFound($"admin.html bulunamadı: {adminPath}");

    ctx.Response.ContentType = "text/html; charset=utf-8";
    await ctx.Response.SendFileAsync(adminPath);
    return Results.Empty;
});

app.MapGet("/api/gallery", (IWebHostEnvironment env) =>
{
    var galleryDir = Path.Combine(env.WebRootPath, "assets", "gallery");
    if (!Directory.Exists(galleryDir))
        Directory.CreateDirectory(galleryDir);

    var allowedExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    var files = Directory.GetFiles(galleryDir)
        .Where(f => allowedExts.Contains(Path.GetExtension(f)))
        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
        .Select(f => $"/assets/gallery/{Path.GetFileName(f)}")
        .ToArray();

    return Results.Ok(files);
});

app.MapGet("/api/availability", async (IBookingRepository repo, CancellationToken ct) =>
{
    var bookings = await repo.GetAllBookingsAsync(ct);
    var blocked = await repo.GetBlockedDatesAsync(ct);

    var busyRanges = new List<object>();

    foreach (var b in bookings.Where(x => x.Status == BookingStatus.Confirmed))
    {
        busyRanges.Add(new
        {
            startDate = b.CheckIn.ToString("yyyy-MM-dd"),
            endDate = b.CheckOut.ToString("yyyy-MM-dd"),
            reason = "Booked"
        });
    }

    foreach (var bd in blocked)
    {
        busyRanges.Add(new
        {
            startDate = bd.StartDate.ToString("yyyy-MM-dd"),
            endDate = bd.EndDate.ToString("yyyy-MM-dd"),
            reason = bd.Reason ?? "Blocked"
        });
    }

    return Results.Ok(busyRanges);
});

app.MapGet("/api/quote", (DateOnly checkIn, DateOnly checkOut, BookingApplicationService service) =>
{
    try
    {
        var quote = service.GetQuote(new QuoteRequestDto(checkIn, checkOut));
        return Results.Ok(quote);
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/bookings", async (
    CreateBookingRequestDto request,
    BookingApplicationService service,
    CancellationToken ct) =>
{
    try
    {
        var created = await service.CreateBookingAsync(request, ct);
        return Results.Ok(created);
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapGet("/api/admin/bookings", async (
    HttpRequest http,
    BookingApplicationService service,
    CancellationToken ct) =>
{
    if (!IsAuthorized(http, adminPassword))
        return Results.Unauthorized();

    var items = await service.GetAllBookingsAsync(ct);
    return Results.Ok(items);
});

app.MapPatch("/api/admin/bookings/{id:guid}/status", async (
    Guid id,
    UpdateBookingStatusDto body,
    HttpRequest http,
    BookingApplicationService service,
    CancellationToken ct) =>
{
    if (!IsAuthorized(http, adminPassword))
        return Results.Unauthorized();

    var updated = await service.UpdateStatusAsync(id, body.Status, ct);
    return updated is null ? Results.NotFound() : Results.Ok(updated);
});

app.MapDelete("/api/admin/bookings/{id:guid}", async (
    Guid id,
    HttpRequest http,
    VillaDbContext? db,
    CancellationToken ct) =>
{
    if (!IsAuthorized(http, adminPassword))
        return Results.Unauthorized();

    if (db is not null)
    {
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (booking is null)
            return Results.NotFound();

        db.Bookings.Remove(booking);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    var removed = InMemoryBookingRepository.RemoveBooking(id);
    return removed ? Results.NoContent() : Results.NotFound();
});

app.MapGet("/api/admin/blocked-dates", async (
    HttpRequest http,
    IBookingRepository repo,
    CancellationToken ct) =>
{
    if (!IsAuthorized(http, adminPassword))
        return Results.Unauthorized();

    var list = await repo.GetBlockedDatesAsync(ct);
    return Results.Ok(list);
});

app.MapPost("/api/admin/blocked-dates", async (
    CreateBlockedDateDto dto,
    HttpRequest http,
    IBookingRepository repo,
    CancellationToken ct) =>
{
    if (!IsAuthorized(http, adminPassword))
        return Results.Unauthorized();

    if (dto.EndDate <= dto.StartDate)
        return Results.BadRequest(new { error = "Bitiş tarihi başlangıç tarihinden sonra olmalıdır." });

    var created = await repo.AddBlockedDateAsync(new BlockedDate
    {
        StartDate = dto.StartDate,
        EndDate = dto.EndDate,
        Reason = dto.Reason
    }, ct);

    return Results.Ok(created);
});

app.MapDelete("/api/admin/blocked-dates/{id:guid}", async (
    Guid id,
    HttpRequest http,
    VillaDbContext? db,
    CancellationToken ct) =>
{
    if (!IsAuthorized(http, adminPassword))
        return Results.Unauthorized();

    if (db is not null)
    {
        var blocked = await db.BlockedDates.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (blocked is null)
            return Results.NotFound();

        db.BlockedDates.Remove(blocked);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    var removed = InMemoryBookingRepository.RemoveBlockedDate(id);
    return removed ? Results.NoContent() : Results.NotFound();
});

app.Run();

static string NormalizePostgresConnectionString(string raw)
{
    if (string.IsNullOrWhiteSpace(raw))
        return string.Empty;

    var trimmed = raw.Trim();
    if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
        !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        return trimmed;
    }

    var uri = new Uri(trimmed);
    var userInfoParts = uri.UserInfo.Split(':', 2);
    var username = Uri.UnescapeDataString(userInfoParts[0]);
    var password = userInfoParts.Length > 1 ? Uri.UnescapeDataString(userInfoParts[1]) : string.Empty;
    var database = uri.AbsolutePath.Trim('/');

    var builder = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Database = string.IsNullOrWhiteSpace(database) ? "postgres" : database,
        Username = username,
        Password = password,
        SslMode = SslMode.Require,
        TrustServerCertificate = true
    };

    return builder.ConnectionString;
}

static bool IsAuthorized(HttpRequest request, string expectedPassword)
{
    var provided = request.Headers["X-Admin-Password"].FirstOrDefault();
    return !string.IsNullOrEmpty(provided) && provided == expectedPassword;
}

internal sealed class InMemoryBookingRepository : IBookingRepository
{
    private static readonly List<Booking> Bookings = [];
    private static readonly List<BlockedDate> Blocked = [];
    private static readonly List<EmailLog> Logs = [];

    public static bool RemoveBooking(Guid id)
    {
        var item = Bookings.FirstOrDefault(b => b.Id == id);
        return item is not null && Bookings.Remove(item);
    }

    public static bool RemoveBlockedDate(Guid id)
    {
        var item = Blocked.FirstOrDefault(b => b.Id == id);
        return item is not null && Blocked.Remove(item);
    }

    public Task<bool> HasDateConflictAsync(DateOnly checkIn, DateOnly checkOut, CancellationToken ct = default)
    {
        var conflict = Bookings.Any(b =>
            b.Status == BookingStatus.Confirmed &&
            b.CheckIn < checkOut &&
            b.CheckOut > checkIn) ||
            Blocked.Any(bd => bd.StartDate < checkOut && bd.EndDate > checkIn);
        return Task.FromResult(conflict);
    }

    public Task<Booking> AddBookingAsync(Booking booking, CancellationToken ct = default)
    {
        Bookings.Insert(0, booking);
        return Task.FromResult(booking);
    }

    public Task<IReadOnlyList<Booking>> GetAllBookingsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Booking>>(Bookings.ToList());

    public Task<Booking?> GetBookingByIdAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult(Bookings.FirstOrDefault(b => b.Id == id));

    public Task<bool> UpdateStatusAsync(Guid id, BookingStatus status, CancellationToken ct = default)
    {
        var item = Bookings.FirstOrDefault(b => b.Id == id);
        if (item is null) return Task.FromResult(false);
        item.Status = status;
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<BlockedDate>> GetBlockedDatesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BlockedDate>>(Blocked.ToList());

    public Task<BlockedDate> AddBlockedDateAsync(BlockedDate blockedDate, CancellationToken ct = default)
    {
        Blocked.Add(blockedDate);
        return Task.FromResult(blockedDate);
    }

    public Task AddEmailLogAsync(EmailLog log, CancellationToken ct = default)
    {
        Logs.Add(log);
        return Task.CompletedTask;
    }
}
