using System.Globalization;
using System.Text.Encodings.Web;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Kineline.Api.Features.Email;

public sealed class EmailService(IOptions<EmailOptions> options) : IEmailService
{
    private static readonly TimeZoneInfo KinelineTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
    private static readonly CultureInfo FrenchBelgium = CultureInfo.GetCultureInfo("fr-BE");
    private readonly EmailOptions settings = options.Value;

    public Task SendReservationConfirmationAsync(ReservationEmailDetails details, CancellationToken ct)
    {
        var date = FormatDate(details.StartsAtUtc);
        var safeName = HtmlEncoder.Default.Encode(details.FirstName);
        var safeActivity = HtmlEncoder.Default.Encode(details.ActivityName);
        var subject = "Votre réservation chez Kineline";
        var text = $"Bonjour {details.FirstName},\n\n" +
                   $"Votre réservation pour {details.ActivityName} a bien été enregistrée.\n" +
                   $"Séance : {date} ({details.DurationMinutes} minutes)\n" +
                   $"Nombre de personnes : {details.PartySize}\n" +
                   $"Paiement : {details.PaymentMethod} — {details.PaymentStatus}\n\n" +
                   "À bientôt chez Kineline !";
        var html = $"<p>Bonjour {safeName},</p>" +
                   $"<p>Votre réservation pour <strong>{safeActivity}</strong> a bien été enregistrée.</p>" +
                   "<ul>" +
                   $"<li>Séance : {HtmlEncoder.Default.Encode(date)} ({details.DurationMinutes} minutes)</li>" +
                   $"<li>Nombre de personnes : {details.PartySize}</li>" +
                   $"<li>Paiement : {HtmlEncoder.Default.Encode(details.PaymentMethod)} — {HtmlEncoder.Default.Encode(details.PaymentStatus)}</li>" +
                   "</ul><p>À bientôt chez Kineline !</p>";

        return SendAsync(details.RecipientEmail, subject, text, html, ct);
    }

    public Task SendSessionCancellationAsync(SessionCancellationEmailDetails details, CancellationToken ct)
    {
        var date = FormatDate(details.StartsAtUtc);
        var safeName = HtmlEncoder.Default.Encode(details.FirstName);
        var safeActivity = HtmlEncoder.Default.Encode(details.ActivityName);
        var safeReason = HtmlEncoder.Default.Encode(details.Reason);
        var subject = "Votre séance Kineline a été annulée";
        var text = $"Bonjour {details.FirstName},\n\n" +
                   $"La séance de {details.ActivityName} prévue le {date} a été annulée par Kineline.\n" +
                   $"Motif : {details.Reason}\n" +
                   $"Votre réservation concernait {details.PartySize} place(s).\n\n" +
                   "Nous sommes désolés pour ce changement. À bientôt chez Kineline !";
        var html = $"<p>Bonjour {safeName},</p>" +
                   $"<p>La séance de <strong>{safeActivity}</strong> prévue le {HtmlEncoder.Default.Encode(date)} a été annulée par Kineline.</p>" +
                   $"<p>Motif : {safeReason}</p>" +
                   $"<p>Votre réservation concernait {details.PartySize} place(s).</p>" +
                   "<p>Nous sommes désolés pour ce changement. À bientôt chez Kineline !</p>";

        return SendAsync(details.RecipientEmail, subject, text, html, ct);
    }

    public Task SendInactivityReminderAsync(
        string recipientEmail,
        string firstName,
        DateTimeOffset lastAttendanceAtUtc,
        CancellationToken ct)
    {
        var date = FormatDate(lastAttendanceAtUtc);
        var safeName = HtmlEncoder.Default.Encode(firstName);
        var safeDate = HtmlEncoder.Default.Encode(date);
        var subject = "Kineline espère vous revoir bientôt";
        var text = $"Bonjour {firstName},\n\n" +
                   $"Votre dernière présence chez Kineline remonte au {date}. " +
                   "Nous serions heureux de vous accueillir à nouveau pour une séance.\n\n" +
                   "À bientôt chez Kineline !";
        var html = $"<p>Bonjour {safeName},</p>" +
                   $"<p>Votre dernière présence chez Kineline remonte au {safeDate}. " +
                   "Nous serions heureux de vous accueillir à nouveau pour une séance.</p>" +
                   "<p>À bientôt chez Kineline !</p>";

        return SendAsync(recipientEmail, subject, text, html, ct);
    }

    private async Task SendAsync(
        string recipientEmail,
        string subject,
        string textBody,
        string htmlBody,
        CancellationToken ct)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.SenderName, settings.SenderAddress));
        message.To.Add(MailboxAddress.Parse(recipientEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder { TextBody = textBody, HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort, SecureSocketOptions.None, ct);
        try
        {
            await MailKit.IMailTransportExtensions.SendAsync(client, message, ct);
        }
        finally
        {
            if (client.IsConnected)
                await client.DisconnectAsync(true, CancellationToken.None);
        }
    }

    private static string FormatDate(DateTimeOffset startsAtUtc) =>
        TimeZoneInfo.ConvertTime(startsAtUtc, KinelineTimeZone)
            .ToString("dddd d MMMM yyyy 'à' HH:mm", FrenchBelgium);
}
