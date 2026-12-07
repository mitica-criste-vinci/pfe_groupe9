using Kineline.Api.Data;
using Kineline.Api.Data.Entities;

namespace Kineline.Api.Services;

/// <summary>
/// Écrit dans le journal. Règle du total de séances d’un abonnement :
/// séances de la formule + ajustements manuels de crédits. Les crédits rendus lors d’une
/// désinscription (<see cref="AdjustmentReasons.ReservationCancelled"/>) ne changent pas ce total,
/// ils annulent simplement une consommation.
/// </summary>
public static class SubscriptionJournal
{
    public static void Record(
        ApplicationDbContext db,
        ClientSubscription subscription,
        string kind,
        int creditsBefore,
        DateTimeOffset expiresBefore,
        string reason,
        string? comment,
        string? performedByUserId)
    {
        db.SubscriptionAdjustments.Add(new SubscriptionAdjustment
        {
            ClientSubscription = subscription,
            Kind = kind,
            CreditsBefore = creditsBefore,
            CreditsAfter = subscription.CreditsRemaining,
            CreditsDelta = subscription.CreditsRemaining - creditsBefore,
            ExpiresBeforeUtc = expiresBefore,
            ExpiresAfterUtc = subscription.ExpiresAtUtc,
            DaysDelta = (int)Math.Round((subscription.ExpiresAtUtc - expiresBefore).TotalDays),
            Reason = reason,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            PerformedByUserId = performedByUserId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
    }
}
