namespace Cekirdek.Modeller;

public sealed record TipDolulukDetayi(
    ParkYeriTipi Tip,
    int Toplam,
    int Dolu,
    int Bos);

public sealed record DolulukOzeti(
    string SubeKodu,
    int ToplamYer,
    int DoluYer,
    int BosYer,
    double DolulukOrani,
    IReadOnlyList<TipDolulukDetayi> TipDagilimi);
