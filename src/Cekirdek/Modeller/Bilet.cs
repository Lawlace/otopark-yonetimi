namespace Cekirdek.Modeller;

/// <summary>
/// Otoparka giriş yapan bir aracın aktif veya tamamlanmış park oturumunu temsil eder.
/// </summary>
public sealed record Bilet(
    Guid Id,
    string Plaka,
    AracTipi AracTipi,
    Guid ParkYeriId,
    string SubeKodu,
    DateTimeOffset GirisZamani,
    DateTimeOffset? CikisZamani,
    decimal HesaplananUcret,
    bool AktifMi,
    bool KayipBiletMi = false);
