namespace Kineline.Api.Services;

/// <summary>Moyens de paiement acceptés. Stockés tels quels dans Payment.Method.</summary>
public static class PaymentMethods
{
    /// <summary>Payé par le client lui-même sur le site.</summary>
    public const string Online = "Online";
    /// <summary>Payé sur un téléphone en scannant le QR code affiché à l’accueil.</summary>
    public const string QrCode = "QrCode";
    /// <summary>Espèces encaissées à l’accueil.</summary>
    public const string Cash = "Cash";
    /// <summary>Carte bancaire sur le terminal de l’accueil.</summary>
    public const string Card = "Card";

    public static bool IsDesk(string method) => method is Cash or Card;
    public static bool IsProvider(string method) => method is Online or QrCode;
}

public static class PaymentStatuses
{
    public const string Pending = "Pending";
    public const string Paid = "Paid";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";
    /// <summary>Remboursé par Kinéline (séance payée à l’unité, annulée par Kinéline).</summary>
    public const string Refunded = "Refunded";
}

public static class SubscriptionStatuses
{
    public const string Active = "Active";
}

/// <summary>État calculé d’un abonnement, pour l’affichage.</summary>
public static class SubscriptionStates
{
    public const string Active = "Active";
    /// <summary>Acheté par anticipation, pas encore commencé.</summary>
    public const string Upcoming = "Upcoming";
    public const string Exhausted = "Exhausted";
    public const string Expired = "Expired";
}

public static class ReservationStatuses
{
    public const string Confirmed = "Confirmed";
    /// <summary>
    /// Le client a invité des personnes : la réservation (et les places) est gardée le temps
    /// du paiement en ligne des invités, puis confirmée, ou annulée si le paiement n’aboutit pas.
    /// </summary>
    public const string PendingPayment = "PendingPayment";
    public const string Cancelled = "Cancelled";
    /// <summary>
    /// Annulée par le client après la date limite : la place est libérée mais la séance
    /// reste décomptée de l’abonnement.
    /// </summary>
    public const string LateCancelled = "LateCancelled";
}

public static class BillingRoles
{
    /// <summary>Personnel autorisé à encaisser à l’accueil. Ajouter « Secretaire » quand le rôle existera.</summary>
    public const string Staff = "Etudiant,Gestionnaire";
    /// <summary>Personnel autorisé à consulter la caisse globale.</summary>
    public const string Managers = "Gestionnaire";
}

public static class AdjustmentKinds
{
    public const string Credits = "Credits";
    public const string Extension = "Extension";
}

public static class AdjustmentReasons
{
    public const string KinelineCancellation = "KinelineCancellation";
    public const string MedicalCertificate = "MedicalCertificate";
    public const string Goodwill = "Goodwill";
    public const string Correction = "Correction";
    public const string Other = "Other";
    /// <summary>Automatique : crédit rendu quand un gestionnaire désinscrit un client d’une séance.</summary>
    public const string ReservationCancelled = "ReservationCancelled";

    /// <summary>Motifs qu’un gestionnaire peut choisir.</summary>
    public static readonly string[] Manual = [KinelineCancellation, MedicalCertificate, Goodwill, Correction, Other];

    public static bool IsManual(string? reason) => reason is not null && Manual.Contains(reason);
}
