namespace Cekirdek.Modeller;

/// <summary>
/// Aylık, yıllık veya VIP otopark aboneliğini temsil eder.
/// </summary>
public sealed record Abonelik(
    Guid Id,
    string Plaka,
    string MusteriAdi,
    AbonelikPlani Plan,
    decimal IndirimOrani,
    DateTimeOffset BaslangicTarihi,
    DateTimeOffset BitisTarihi,
    bool AktifMi);

public sealed record AbonelikPlanOzeti(
    AbonelikPlani Plan,
    int AktifAdet);
