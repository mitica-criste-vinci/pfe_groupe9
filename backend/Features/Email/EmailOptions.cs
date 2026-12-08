namespace Kineline.Api.Features.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 1025;
    public string SenderAddress { get; set; } = "no-reply@kineline.local";
    public string SenderName { get; set; } = "Kineline";
}
