namespace Cekirdek;

/// <summary>
/// Araç plakalarının tüm servislerde tutarlı biçimde temizlenmesi ve büyük harfe dönüştürülmesini sağlar.
/// </summary>
public static class PlakaYardimcisi
{
    public static string Duzenle(string plaka)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);
        return string.Join(' ', plaka.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    public static string? DuzenleVeyaBos(string? plaka) =>
        string.IsNullOrWhiteSpace(plaka) ? null : Duzenle(plaka);
}
