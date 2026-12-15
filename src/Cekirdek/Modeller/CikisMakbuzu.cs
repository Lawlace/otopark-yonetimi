namespace Cekirdek.Modeller;

/// <summary>
/// Araç çıkışı tamamlandığında kapatılan bilet ve kesilen ödeme makbuzunu bir arada taşır.
/// </summary>
public sealed record CikisMakbuzu(
    Bilet Bilet,
    Odeme Odeme);
