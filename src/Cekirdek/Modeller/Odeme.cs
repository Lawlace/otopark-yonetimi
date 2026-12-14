namespace Cekirdek.Modeller;

/// <summary>
/// Bir park biletine ait finansal ödeme ve makbuz kaydını temsil eder.
/// </summary>
public sealed record Odeme(
    Guid Id,
    Guid BiletId,
    string Plaka,
    decimal Tutar,
    OdemeYontemi Yontem,
    OdemeDurumu Durum,
    string MakbuzNo,
    DateTimeOffset IslemZamani);

public sealed record OdemeYontemiOzeti(
    OdemeYontemi Yontem,
    int IslemAdedi,
    decimal ToplamTutar);
