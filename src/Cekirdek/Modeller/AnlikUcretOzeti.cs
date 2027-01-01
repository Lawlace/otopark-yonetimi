namespace Cekirdek.Modeller;

/// <summary>
/// Otoparkta halen içeride bulunan bir aracın çıkış yapmadan önceki anlık süre ve tahmini ücret bilgisini taşır.
/// </summary>
public sealed record AnlikUcretOzeti(
    string Plaka,
    AracTipi AracTipi,
    string SubeKodu,
    DateTimeOffset GirisZamani,
    DateTimeOffset SorguZamani,
    double GecenDakika,
    decimal TahminiUcret,
    AbonelikPlani? AktifAbonelikPlani,
    decimal AbonelikIndirimOrani);
