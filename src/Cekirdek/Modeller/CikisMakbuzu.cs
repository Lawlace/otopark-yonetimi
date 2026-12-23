namespace Cekirdek.Modeller;

/// <summary>
/// Araç çıkışı tamamlandığında kapatılan bilet, kesilen ödeme makbuzu ve uygulanan abonelik indirimini taşır.
/// </summary>
public sealed record CikisMakbuzu(
    Bilet Bilet,
    Odeme Odeme,
    decimal UygulananIndirimOrani = 0m);
