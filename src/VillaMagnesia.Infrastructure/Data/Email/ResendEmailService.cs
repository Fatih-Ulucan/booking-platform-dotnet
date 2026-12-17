using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using VillaMagnesia.Application.Interfaces;
using VillaMagnesia.Domain.Entities;
using VillaMagnesia.Domain.Enums;

namespace VillaMagnesia.Infrastructure.Email;

public sealed class ResendSettings
{
    public string ApiKey { get; set; } = string.Empty;
    public string FromEmail { get; set; } = "onboarding@resend.dev";
    public string OwnerEmail { get; set; } = "villamagnesi@gmail.com";
}

public sealed class ResendEmailNotificationService : IEmailNotificationService
{
    private readonly HttpClient _httpClient;
    private readonly ResendSettings _settings;
    private readonly IBookingRepository _repository;

    public ResendEmailNotificationService(
        HttpClient httpClient,
        ResendSettings settings,
        IBookingRepository repository)
    {
        _httpClient = httpClient;
        _settings = settings;
        _repository = repository;
    }

    public async Task SendBookingReceivedEmailsAsync(Booking booking, CancellationToken ct = default)
    {
        var ownerSubject = $"🏡 Yeni Rezervasyon Talebi — {booking.GuestFullName} ({booking.CheckIn:dd.MM.yyyy} - {booking.CheckOut:dd.MM.yyyy})";
        var ownerHtml = BuildOwnerNotificationHtml(booking);
        await SendEmailAsync(_settings.OwnerEmail, ownerSubject, ownerHtml, booking.Id, ct);

        bool isEn = IsEnglish(booking.Language);
        var guestSubject = isEn
            ? "Villa Magnesia — Your Booking Request Has Been Received"
            : "Villa Magnesia — Rezervasyon Talebiniz Alındı";
        var guestHtml = isEn
            ? BuildGuestReceivedHtmlEn(booking)
            : BuildGuestReceivedHtmlTr(booking);
        await SendEmailAsync(booking.GuestEmail, guestSubject, guestHtml, booking.Id, ct);
    }

    public async Task SendBookingConfirmedEmailAsync(Booking booking, CancellationToken ct = default)
    {
        bool isEn = IsEnglish(booking.Language);
        var subject = isEn
            ? "Villa Magnesia — Your Booking Is Confirmed!"
            : "Villa Magnesia — Rezervasyonunuz Onaylandı!";
        var html = isEn
            ? BuildGuestConfirmedHtmlEn(booking)
            : BuildGuestConfirmedHtmlTr(booking);

        await SendEmailAsync(booking.GuestEmail, subject, html, booking.Id, ct);
    }

    private static bool IsEnglish(LanguageCode language)
    {
        return string.Equals(language.ToString(), "En", StringComparison.OrdinalIgnoreCase)
               || string.Equals(language.ToString(), "English", StringComparison.OrdinalIgnoreCase);
    }

    private async Task SendEmailAsync(string toEmail, string subject, string htmlBody, Guid bookingId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_settings.ApiKey))
        {
            const string missingKeyMsg = "RESEND_API_KEY tanımlı değil.";
            Console.WriteLine($"[Resend Error] {missingKeyMsg} Alıcı: {toEmail}");
            await WriteEmailLogAsync(bookingId, toEmail, subject, false, missingKeyMsg, ct);
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);

        var payload = new
        {
            from = $"Villa Magnesia <{_settings.FromEmail}>",
            to = new[] { toEmail },
            subject,
            html = htmlBody
        };

        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        try
        {
            using var response = await _httpClient.SendAsync(request, ct);
            var responseBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[Resend Error] {(int)response.StatusCode} ({toEmail}): {responseBody}");
            }

            await WriteEmailLogAsync(
                bookingId,
                toEmail,
                subject,
                response.IsSuccessStatusCode,
                response.IsSuccessStatusCode ? null : responseBody,
                ct);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Resend Exception] ({toEmail}): {ex.Message}");
            await WriteEmailLogAsync(bookingId, toEmail, subject, false, ex.Message, ct);
        }
    }

    private async Task WriteEmailLogAsync(
        Guid bookingId,
        string recipientEmail,
        string subject,
        bool isSuccess,
        string? errorMessage,
        CancellationToken ct)
    {
        var log = new EmailLog();
        _ = (bookingId, recipientEmail, subject, isSuccess, errorMessage);
        await _repository.AddEmailLogAsync(log, ct);
    }

    private static string BuildOwnerNotificationHtml(Booking b)
    {
        var tr = new CultureInfo("tr-TR");
        var notes = string.IsNullOrWhiteSpace(b.Notes) ? "Belirtilmedi" : System.Net.WebUtility.HtmlEncode(b.Notes);
        var name = System.Net.WebUtility.HtmlEncode(b.GuestFullName);
        var email = System.Net.WebUtility.HtmlEncode(b.GuestEmail);
        var phone = System.Net.WebUtility.HtmlEncode(b.GuestPhone);
        var langText = IsEnglish(b.Language) ? "İngilizce (EN)" : "Türkçe (TR)";

        return $$"""
<!DOCTYPE html>
<html lang="tr">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1.0"></head>
<body style="margin:0;padding:0;background:#eef2f6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#162230;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:28px 14px;">
    <tr>
      <td align="center">
        <table role="presentation" width="640" cellspacing="0" cellpadding="0" style="max-width:640px;width:100%;background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #d5e0ec;box-shadow:0 12px 30px rgba(22,58,89,0.08);">
          <tr>
            <td style="background:linear-gradient(135deg,#163a59 0%,#1f5c87 100%);padding:30px 32px;border-bottom:4px solid #c5933b;color:#ffffff;">
              <div style="font-size:12px;letter-spacing:1.8px;text-transform:uppercase;color:#ffdf9e;font-weight:700;">VILLA MAGNESIA • YÖNETİM BİLDİRİMİ</div>
              <h1 style="margin:8px 0 4px;font-size:24px;font-weight:800;color:#ffffff;">Yeni Rezervasyon Talebi Geldi</h1>
              <p style="margin:0;font-size:14px;color:#dce8f3;">Talep No: <strong>{{b.Id.ToString()[..8].ToUpper()}}</strong> &bull; Dil Tercihi: {{langText}}</p>
            </td>
          </tr>
          <tr>
            <td style="padding:28px 32px;">
              <div style="background:#fbf5e8;border:1px solid #e7d2a4;border-left:4px solid #c5933b;border-radius:10px;padding:14px 18px;margin-bottom:22px;">
                <strong style="color:#7c5412;font-size:14px;">Hızlı Aksiyon:</strong>
                <span style="color:#5c4314;font-size:14px;"> Misafire 1–2 saat içinde dönüş yapılacağı bildirildi. Admin panelinden kontrol edip onaylayabilir veya doğrudan arayabilirsiniz.</span>
              </div>

              <h2 style="font-size:15px;text-transform:uppercase;letter-spacing:0.6px;color:#185a82;margin:0 0 12px;border-bottom:1px solid #e1e8f0;padding-bottom:6px;">Misafir Bilgileri</h2>
              <table width="100%" cellspacing="0" cellpadding="8" style="font-size:14px;margin-bottom:22px;">
                <tr><td style="color:#586778;width:38%;">Ad Soyad</td><td style="font-weight:700;">{{name}}</td></tr>
                <tr style="background:#f8fafc;"><td style="color:#586778;">Telefon</td><td style="font-weight:700;"><a href="tel:{{phone}}" style="color:#185a82;text-decoration:none;">{{phone}}</a></td></tr>
                <tr><td style="color:#586778;">E-posta</td><td style="font-weight:700;"><a href="mailto:{{email}}" style="color:#185a82;text-decoration:none;">{{email}}</a></td></tr>
                <tr style="background:#f8fafc;"><td style="color:#586778;">Yetişkin Sayısı</td><td style="font-weight:700;">{{b.GuestsCount}} Kişi</td></tr>
                <tr><td style="color:#586778;">Misafir Notu</td><td style="font-weight:600;color:#2c3e50;">{{notes}}</td></tr>
              </table>

              <h2 style="font-size:15px;text-transform:uppercase;letter-spacing:0.6px;color:#185a82;margin:0 0 12px;border-bottom:1px solid #e1e8f0;padding-bottom:6px;">Konaklama &amp; Ücret Özeti</h2>
              <table width="100%" cellspacing="0" cellpadding="10" style="font-size:14px;border:1px solid #dce5ef;border-radius:10px;border-collapse:separate;overflow:hidden;">
                <tr style="background:#f3f7fb;"><td style="color:#586778;">Tarihler</td><td align="right" style="font-weight:800;color:#162230;">{{b.CheckIn:dd.MM.yyyy}} &rarr; {{b.CheckOut:dd.MM.yyyy}} ({{b.Nights}} Gece)</td></tr>
                <tr><td style="color:#586778;">Konaklama Bedeli</td><td align="right" style="font-weight:700;">{{b.AccommodationTotal.ToString("N2", tr)}} TL</td></tr>
                <tr style="background:#f8fafc;"><td style="color:#586778;">Temizlik Ücreti</td><td align="right" style="font-weight:700;">{{b.CleaningFee.ToString("N2", tr)}} TL</td></tr>
                <tr><td style="color:#586778;">Toplam (Depozito Hariç)</td><td align="right" style="font-weight:800;color:#185a82;">{{b.GrandTotalBeforeDeposit.ToString("N2", tr)}} TL</td></tr>
                <tr style="background:#fffdf8;"><td style="color:#7c5412;font-weight:700;">%20 Kapora Tutarı</td><td align="right" style="font-weight:800;color:#8c5d11;font-size:16px;">{{b.Deposit20Percent.ToString("N2", tr)}} TL</td></tr>
                <tr><td style="color:#586778;">Girişte Kalan Bakiye</td><td align="right" style="font-weight:700;">{{b.RemainingBalance.ToString("N2", tr)}} TL</td></tr>
                <tr style="background:#f3f7fb;"><td style="color:#586778;">İadeli Depozito</td><td align="right" style="font-weight:700;">{{b.SecurityDeposit.ToString("N2", tr)}} TL</td></tr>
              </table>
            </td>
          </tr>
          <tr>
            <td style="background:#1a2c3e;color:#dce6f0;padding:18px 32px;font-size:12px;text-align:center;">
              Villa Magnesia Boutique Stay &bull; Altınoluk / Edremit / Balıkesir &bull; Belge No: 10-1874
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>
""";
    }

    private static string BuildGuestReceivedHtmlTr(Booking b)
    {
        var tr = new CultureInfo("tr-TR");
        var name = System.Net.WebUtility.HtmlEncode(b.GuestFullName);
        var refCode = b.Id.ToString()[..8].ToUpper();

        return $$"""
<!DOCTYPE html>
<html lang="tr">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1.0"></head>
<body style="margin:0;padding:0;background:#f2f4f7;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#162230;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 14px;">
    <tr>
      <td align="center">
        <table role="presentation" width="640" cellspacing="0" cellpadding="0" style="max-width:640px;width:100%;background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #dce5ef;box-shadow:0 14px 36px rgba(22,58,89,0.08);">
          <tr>
            <td style="background:linear-gradient(135deg,#163a59 0%,#1f5c87 100%);padding:36px 34px;border-bottom:4px solid #c5933b;text-align:center;color:#ffffff;">
              <div style="font-size:12px;letter-spacing:2.2px;text-transform:uppercase;color:#ffdf9e;font-weight:700;">VILLA MAGNESIA &bull; BOUTIQUE STAY</div>
              <h1 style="margin:10px 0 8px;font-size:26px;font-weight:800;color:#ffffff;">Rezervasyon Talebiniz Alındı</h1>
              <p style="margin:0;font-size:14px;color:#e3edf7;">Talep Referans Kodunuz: <strong style="color:#ffdf9e;">#{{refCode}}</strong></p>
            </td>
          </tr>
          <tr>
            <td style="padding:32px 34px;">
              <p style="font-size:15px;line-height:1.7;margin:0 0 14px;">Sayın <strong>{{name}}</strong>,</p>
              <p style="font-size:15px;line-height:1.7;color:#334557;margin:0 0 22px;">
                Altınoluk’taki tamamen müstakil, özel havuzlu aile villamız <strong>Villa Magnesia</strong>’yı tercih ettiğiniz için teşekkür ederiz. Rezervasyon talebiniz sistemimize başarıyla ulaşmış olup şu anda <strong>onay ve müsaitlik kontrolü</strong> aşamasındadır.
              </p>
              <div style="background:linear-gradient(135deg,#fffdf8 0%,#fbf3e2 100%);border:1.5px solid #e3c88c;border-left:5px solid #c5933b;border-radius:12px;padding:18px 20px;margin-bottom:24px;">
                <div style="font-size:15px;font-weight:800;color:#7c5412;margin-bottom:6px;">⏳ Ödeme ve İletişim Süreci (1–2 Saat İçinde)</div>
                <p style="margin:0;font-size:14px;line-height:1.65;color:#543e16;">
                  Rezervasyonunuzu kesinleştirmek, <strong>%20 kapora</strong> işlemini tamamlamak ve <strong>girişteki kalan ödemenizi</strong> nasıl gerçekleştirmek istediğinizi (<strong>banka havalesi / EFT, nakit vb.</strong>) planlamak için ev sahibimiz <strong>1–2 saat içinde</strong> belirttiğiniz telefon numarası veya e-posta adresi üzerinden sizinle iletişime geçecektir.
                </p>
              </div>
              <h2 style="font-size:14px;text-transform:uppercase;letter-spacing:0.8px;color:#185a82;margin:0 0 10px;">Rezervasyon &amp; Ücret Özeti</h2>
              <table width="100%" cellspacing="0" cellpadding="11" style="font-size:14px;border:1px solid #dce5ef;border-radius:12px;border-collapse:separate;overflow:hidden;margin-bottom:24px;">
                <tr style="background:#f4f7fb;"><td style="color:#586778;">Giriş / Çıkış Tarihleri</td><td align="right" style="font-weight:800;">{{b.CheckIn:dd.MM.yyyy}} &rarr; {{b.CheckOut:dd.MM.yyyy}}</td></tr>
                <tr><td style="color:#586778;">Konaklama Süresi / Misafir</td><td align="right" style="font-weight:700;">{{b.Nights}} Gece &bull; {{b.GuestsCount}} Yetişkin</td></tr>
                <tr style="background:#f8fafc;"><td style="color:#586778;">Giriş / Çıkış Saatleri</td><td align="right" style="font-weight:700;">Check-in 15:00 &bull; Check-out 11:00</td></tr>
                <tr><td style="color:#586778;">Konaklama Bedeli</td><td align="right" style="font-weight:700;">{{b.AccommodationTotal.ToString("N2", tr)}} TL</td></tr>
                <tr style="background:#f8fafc;"><td style="color:#586778;">Temizlik Ücreti (3+ gece ücretsiz)</td><td align="right" style="font-weight:700;">{{b.CleaningFee.ToString("N2", tr)}} TL</td></tr>
                <tr style="background:#fffdf8;"><td style="color:#7c5412;font-weight:700;">%20 Ön Ödeme (Kapora)</td><td align="right" style="font-weight:800;color:#8c5d11;font-size:16px;">{{b.Deposit20Percent.ToString("N2", tr)}} TL</td></tr>
                <tr><td style="color:#586778;">Girişte Kalan Bakiye</td><td align="right" style="font-weight:700;">{{b.RemainingBalance.ToString("N2", tr)}} TL</td></tr>
                <tr style="background:#f4f7fb;"><td style="color:#586778;">Standart İadeli Depozito</td><td align="right" style="font-weight:700;">{{b.SecurityDeposit.ToString("N2", tr)}} TL</td></tr>
              </table>
              <div style="background:#f6f9fc;border:1px solid #dce5ef;border-radius:12px;padding:18px 20px;margin-bottom:24px;">
                <div style="font-size:13px;font-weight:800;color:#185a82;text-transform:uppercase;letter-spacing:0.6px;margin-bottom:8px;">Önemli Hatırlatmalar</div>
                <ul style="margin:0;padding-left:18px;font-size:13.5px;line-height:1.7;color:#334557;">
                  <li>Villamız <strong>T.C. Kültür ve Turizm Bakanlığı onaylıdır</strong> (Belge No: <strong>10-1874</strong>). 1774 sayılı Kimlik Bildirme Kanunu gereği girişte tüm misafirlerin geçerli kimlik/pasaport ibrazı zorunludur.</li>
                  <li><strong>7.500 TL</strong> standart güvence depozitosu girişte teslim alınır; çıkış kontrolünde hasar veya kural ihlali olmaması halinde eksiksiz iade edilir.</li>
                  <li>Sakin aile bölgesi gereği <strong>23:00–08:00</strong> saatleri arasında sessizlik beklenmektedir; parti, etkinlik ve evcil hayvan kabul edilmemektedir.</li>
                </ul>
              </div>
              <p style="font-size:14px;line-height:1.65;color:#415466;margin:0;">
                Herhangi bir sorunuz olması halinde bize doğrudan yanıt verebilir veya aşağıdaki iletişim kanallarından ulaşabilirsiniz.
              </p>
            </td>
          </tr>
          <tr>
            <td style="background:#1a2c3e;color:#e6eef6;padding:24px 34px;border-top:3px solid #c5933b;font-size:13px;line-height:1.7;text-align:center;">
              <strong style="font-size:15px;color:#ffffff;">Villa Magnesia | Altınoluk</strong><br />
              Avcılar Mahallesi, 4178 Sokak 9/1, 10870 Edremit / Balıkesir<br />
              Telefon: <a href="tel:+905058016817" style="color:#ffdf9e;text-decoration:none;font-weight:700;">0505 801 68 17</a> &bull;
              E-posta: <a href="mailto:villamagnesi@gmail.com" style="color:#ffdf9e;text-decoration:none;font-weight:700;">villamagnesi@gmail.com</a>
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>
""";
    }

    private static string BuildGuestReceivedHtmlEn(Booking b)
    {
        var en = CultureInfo.InvariantCulture;
        var name = System.Net.WebUtility.HtmlEncode(b.GuestFullName);
        var refCode = b.Id.ToString()[..8].ToUpper();

        return $$"""
<!DOCTYPE html>
<html lang="en">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1.0"></head>
<body style="margin:0;padding:0;background:#f2f4f7;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#162230;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 14px;">
    <tr>
      <td align="center">
        <table role="presentation" width="640" cellspacing="0" cellpadding="0" style="max-width:640px;width:100%;background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #dce5ef;box-shadow:0 14px 36px rgba(22,58,89,0.08);">
          <tr>
            <td style="background:linear-gradient(135deg,#163a59 0%,#1f5c87 100%);padding:36px 34px;border-bottom:4px solid #c5933b;text-align:center;color:#ffffff;">
              <div style="font-size:12px;letter-spacing:2.2px;text-transform:uppercase;color:#ffdf9e;font-weight:700;">VILLA MAGNESIA &bull; BOUTIQUE STAY</div>
              <h1 style="margin:10px 0 8px;font-size:26px;font-weight:800;color:#ffffff;">Booking Request Received</h1>
              <p style="margin:0;font-size:14px;color:#e3edf7;">Reference Code: <strong style="color:#ffdf9e;">#{{refCode}}</strong></p>
            </td>
          </tr>
          <tr>
            <td style="padding:32px 34px;">
              <p style="font-size:15px;line-height:1.7;margin:0 0 14px;">Dear <strong>{{name}}</strong>,</p>
              <p style="font-size:15px;line-height:1.7;color:#334557;margin:0 0 22px;">
                Thank you for choosing <strong>Villa Magnesia</strong>, our detached private-pool family villa in Altınoluk. Your booking request has been successfully received and is currently under availability review.
              </p>
              <div style="background:linear-gradient(135deg,#fffdf8 0%,#fbf3e2 100%);border:1.5px solid #e3c88c;border-left:5px solid #c5933b;border-radius:12px;padding:18px 20px;margin-bottom:24px;">
                <div style="font-size:15px;font-weight:800;color:#7c5412;margin-bottom:6px;">⏳ Payment &amp; Contact (Within 1–2 Hours)</div>
                <p style="margin:0;font-size:14px;line-height:1.65;color:#543e16;">
                  Our host will contact you within <strong>1–2 hours</strong> via phone or email to finalize your reservation, arrange the <strong>20% deposit</strong>, and confirm your preferred method for the <strong>remaining balance upon arrival</strong> (such as <strong>bank transfer / EFT, cash, etc.</strong>).
                </p>
              </div>
              <h2 style="font-size:14px;text-transform:uppercase;letter-spacing:0.8px;color:#185a82;margin:0 0 10px;">Reservation &amp; Rate Summary</h2>
              <table width="100%" cellspacing="0" cellpadding="11" style="font-size:14px;border:1px solid #dce5ef;border-radius:12px;border-collapse:separate;overflow:hidden;margin-bottom:24px;">
                <tr style="background:#f4f7fb;"><td style="color:#586778;">Dates</td><td align="right" style="font-weight:800;">{{b.CheckIn:dd.MM.yyyy}} &rarr; {{b.CheckOut:dd.MM.yyyy}}</td></tr>
                <tr><td style="color:#586778;">Stay / Guests</td><td align="right" style="font-weight:700;">{{b.Nights}} Nights &bull; {{b.GuestsCount}} Adults</td></tr>
                <tr style="background:#f8fafc;"><td style="color:#586778;">Check-in / Check-out</td><td align="right" style="font-weight:700;">15:00 / 11:00</td></tr>
                <tr><td style="color:#586778;">Accommodation Total</td><td align="right" style="font-weight:700;">{{b.AccommodationTotal.ToString("N2", en)}} TL</td></tr>
                <tr style="background:#f8fafc;"><td style="color:#586778;">Cleaning Fee</td><td align="right" style="font-weight:700;">{{b.CleaningFee.ToString("N2", en)}} TL</td></tr>
                <tr style="background:#fffdf8;"><td style="color:#7c5412;font-weight:700;">20% Advance Deposit</td><td align="right" style="font-weight:800;color:#8c5d11;font-size:16px;">{{b.Deposit20Percent.ToString("N2", en)}} TL</td></tr>
                <tr><td style="color:#586778;">Balance Due at Check-in</td><td align="right" style="font-weight:700;">{{b.RemainingBalance.ToString("N2", en)}} TL</td></tr>
                <tr style="background:#f4f7fb;"><td style="color:#586778;">Refundable Security Deposit</td><td align="right" style="font-weight:700;">{{b.SecurityDeposit.ToString("N2", en)}} TL</td></tr>
              </table>
              <p style="font-size:13.5px;line-height:1.7;color:#415466;margin:0;">
                Licensed by the Ministry of Culture and Tourism (Permit No: <strong>10-1874</strong>). Valid ID/passport registration is mandatory for all guests upon arrival.
              </p>
            </td>
          </tr>
          <tr>
            <td style="background:#1a2c3e;color:#e6eef6;padding:24px 34px;border-top:3px solid #c5933b;font-size:13px;line-height:1.7;text-align:center;">
              <strong style="font-size:15px;color:#ffffff;">Villa Magnesia | Altınoluk</strong><br />
              Avcılar Mahallesi, 4178 Sokak 9/1, 10870 Edremit / Balıkesir<br />
              Phone: <a href="tel:+905058016817" style="color:#ffdf9e;text-decoration:none;font-weight:700;">+90 505 801 68 17</a> &bull;
              Email: <a href="mailto:villamagnesi@gmail.com" style="color:#ffdf9e;text-decoration:none;font-weight:700;">villamagnesi@gmail.com</a>
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>
""";
    }

    private static string BuildGuestConfirmedHtmlTr(Booking b)
    {
        var name = System.Net.WebUtility.HtmlEncode(b.GuestFullName);
        return $$"""
<!DOCTYPE html>
<html lang="tr">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1.0"></head>
<body style="margin:0;padding:0;background:#f2f4f7;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#162230;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 14px;">
    <tr>
      <td align="center">
        <table role="presentation" width="640" cellspacing="0" cellpadding="0" style="max-width:640px;width:100%;background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #dce5ef;">
          <tr>
            <td style="background:linear-gradient(135deg,#15572c 0%,#1f7a42 100%);padding:34px;border-bottom:4px solid #c5933b;text-align:center;color:#ffffff;">
              <div style="font-size:12px;letter-spacing:2px;text-transform:uppercase;color:#ffdf9e;font-weight:700;">VILLA MAGNESIA &bull; KESİN REZERVASYON</div>
              <h1 style="margin:10px 0 6px;font-size:26px;font-weight:800;color:#ffffff;">Rezervasyonunuz Onaylandı!</h1>
            </td>
          </tr>
          <tr>
            <td style="padding:30px 34px;font-size:15px;line-height:1.7;color:#2c3e50;">
              <p>Sayın <strong>{{name}}</strong>,</p>
              <p><strong>{{b.CheckIn:dd.MM.yyyy}} – {{b.CheckOut:dd.MM.yyyy}}</strong> ({{b.Nights}} gece) tarihleri arasındaki Villa Magnesia rezervasyonunuz kesin olarak onaylanmıştır.</p>
              <p>Giriş saati <strong>15:00</strong>, çıkış saati <strong>11:00</strong>’dir. Girişte kimlik ibrazı ve standart <strong>7.500 TL</strong> iadeli depozito teslimi yapılacaktır.</p>
              <p>Sizi Altınoluk’ta ağırlamaktan mutluluk duyacağız!</p>
            </td>
          </tr>
          <tr>
            <td style="background:#1a2c3e;color:#e6eef6;padding:20px 34px;font-size:13px;text-align:center;">
              Villa Magnesia &bull; 0505 801 68 17 &bull; villamagnesi@gmail.com
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>
""";
    }

    private static string BuildGuestConfirmedHtmlEn(Booking b)
    {
        var name = System.Net.WebUtility.HtmlEncode(b.GuestFullName);
        return $$"""
<!DOCTYPE html>
<html lang="en">
<head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1.0"></head>
<body style="margin:0;padding:0;background:#f2f4f7;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;color:#162230;">
  <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="padding:32px 14px;">
    <tr>
      <td align="center">
        <table role="presentation" width="640" cellspacing="0" cellpadding="0" style="max-width:640px;width:100%;background:#ffffff;border-radius:16px;overflow:hidden;border:1px solid #dce5ef;">
          <tr>
            <td style="background:linear-gradient(135deg,#15572c 0%,#1f7a42 100%);padding:34px;border-bottom:4px solid #c5933b;text-align:center;color:#ffffff;">
              <div style="font-size:12px;letter-spacing:2px;text-transform:uppercase;color:#ffdf9e;font-weight:700;">VILLA MAGNESIA &bull; CONFIRMED</div>
              <h1 style="margin:10px 0 6px;font-size:26px;font-weight:800;color:#ffffff;">Your Booking Is Confirmed!</h1>
            </td>
          </tr>
          <tr>
            <td style="padding:30px 34px;font-size:15px;line-height:1.7;color:#2c3e50;">
              <p>Dear <strong>{{name}}</strong>,</p>
              <p>Your stay at Villa Magnesia from <strong>{{b.CheckIn:dd.MM.yyyy}} to {{b.CheckOut:dd.MM.yyyy}}</strong> ({{b.Nights}} nights) is officially confirmed.</p>
              <p>Check-in is at <strong>15:00</strong> and check-out is at <strong>11:00</strong>. Valid ID/passport and the standard <strong>7,500 TL</strong> refundable security deposit are required at arrival.</p>
              <p>We look forward to welcoming you in Altınoluk!</p>
            </td>
          </tr>
          <tr>
            <td style="background:#1a2c3e;color:#e6eef6;padding:20px 34px;font-size:13px;text-align:center;">
              Villa Magnesia &bull; +90 505 801 68 17 &bull; villamagnesi@gmail.com
            </td>
          </tr>
        </table>
      </td>
    </tr>
  </table>
</body>
</html>
""";
    }
}
