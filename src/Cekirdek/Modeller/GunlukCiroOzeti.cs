namespace Cekirdek.Modeller;

public sealed record AracTipiCiroDetayi(
    AracTipi AracTipi,
    int IslemAdedi,
    decimal ToplamCiro);

public sealed record GunlukCiroOzeti(
    DateOnly Tarih,
    int TamamlananIslemAdedi,
    decimal ToplamCiro,
    double OrtalamaKalisDakika,
    IReadOnlyList<AracTipiCiroDetayi> AracTipiDagilimi);
