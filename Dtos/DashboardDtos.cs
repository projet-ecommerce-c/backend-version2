namespace Ecommerce.Api.Dtos;

public record DashboardResumeDto(
    int NombreClients, int NombreCommandes, int CommandesAConfirmer, decimal ChiffreAffaires,
    int ProduitsDisponibles, int ProduitsEnRupture);

public record VenteParPeriodeDto(string Periode, int NombreCommandes, decimal Montant);
public record TopProduitDto(int ProduitId, string Nom, int QuantiteVendue, decimal MontantGenere);
public record StockProduitDto(int Id, string Nom, int QuantiteDisponible);
public record StocksDto(
    int Disponibles, int EnRupture,
    IReadOnlyList<StockProduitDto> ProduitsEnRupture, IReadOnlyList<StockProduitDto> StockFaible);
