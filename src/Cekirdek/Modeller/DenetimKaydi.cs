namespace Cekirdek.Modeller;

/// <summary>
/// Sistemde gerçekleşen kritik operasyonların denetim izi (audit log) kaydını temsil eder.
/// </summary>
public sealed record DenetimKaydi(
    Guid Id,
    DenetimOlayTipi OlayTipi,
    string SubeKodu,
    string? Plaka,
    string Aciklama,
    DateTimeOffset Zaman);

public sealed record DenetimOlayOzeti(
    DenetimOlayTipi OlayTipi,
    int KayitAdedi);
