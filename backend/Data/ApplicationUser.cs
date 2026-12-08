using Microsoft.AspNetCore.Identity;

namespace Kineline.Api.Data;

public sealed class ApplicationUser : IdentityUser
{
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public DateOnly BirthDate { get; set; }
    public required string Address { get; set; }
    public bool IsActive { get; set; } = true;
    public bool SmsContactConsent { get; set; }
    public DateTimeOffset? LastInactivityReminderForSessionStartUtc { get; set; }
}
