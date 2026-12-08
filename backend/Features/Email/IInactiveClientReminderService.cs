namespace Kineline.Api.Features.Email;

public interface IInactiveClientReminderService
{
    Task SendDueRemindersAsync(CancellationToken ct);
}
