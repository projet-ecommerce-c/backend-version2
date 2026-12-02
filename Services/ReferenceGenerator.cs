namespace Ecommerce.Api.Services;

public static class ReferenceGenerator
{
    private static string Suffix() => Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    public static string Panier() => $"PAN-{Suffix()}{Suffix()}";
    public static string Commande() => $"CMD-{DateTime.UtcNow:yyyyMMdd}-{Suffix()}";
    public static string Paiement() => $"PAY-{DateTime.UtcNow:yyyyMMdd}-{Suffix()}";
}
