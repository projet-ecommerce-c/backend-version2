namespace Ecommerce.Api.Models;

public enum StatutCommande
{
    EnAttente,
    Confirmee,
    EnPreparation,
    Livree,
    Annulee
}

public enum ModePaiement
{
    ALaLivraison,
    EnLigne
}

/// <summary>Valeurs autorisées pour paiements.statut (contrainte CHECK en base).</summary>
public static class StatutPaiement
{
    public const string EnAttente = "EnAttente";
    public const string Paye = "Paye";
    public const string Echoue = "Echoue";
    public const string Rembourse = "Rembourse";
}
