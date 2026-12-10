namespace Cekirdek.Modeller;

/// <summary>
/// Hiyerarşik otopark yapısındaki tekil bir park yerini temsil eder (Şube -> Bölge -> Park Yeri).
/// </summary>
public sealed record ParkYeri(
    Guid Id,
    string SubeKodu,
    string BolgeAdi,
    string YerNumarasi,
    ParkYeriTipi Tip,
    bool DoluMu);
