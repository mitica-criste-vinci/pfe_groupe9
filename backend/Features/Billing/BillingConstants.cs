namespace Kineline.Api.Billing;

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
}

public static class SubscriptionStatuses
{
    public const string Active = "Active";
}

/// <summary>État calculé d’un abonnement, pour l’affichage.</summary>
public static class SubscriptionStates
{
    public const string Active = "Active";
    public const string Exhausted = "Exhausted";
    public const string Expired = "Expired";
}

public static class BillingRoles
{
    /// <summary>Personnel autorisé à encaisser à l’accueil. Ajouter « Secretaire » quand le rôle existera.</summary>
    public const string Staff = "Etudiant,Gestionnaire";
    /// <summary>Personnel autorisé à consulter la caisse globale.</summary>
    public const string Managers = "Gestionnaire";
}
