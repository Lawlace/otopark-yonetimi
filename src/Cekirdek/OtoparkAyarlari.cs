namespace Cekirdek;

public sealed class OtoparkAyarlari
{
    public const string CokluSubeKapaliMesaji = "Çoklu şube yönetimi devre dışı (Otopark:CokluSubeAktif = false).";

    public string VarsayilanSubeKodu { get; set; } = "SUBE-01";

    public string VarsayilanBolgeAdi { get; set; } = "Zemin Kat";

    public decimal SaatlikUcret { get; set; } = 50m;

    public int UcretsizDakika { get; set; } = 15;

    public decimal KayipBiletUcreti { get; set; } = 500m;

    public decimal HaftaSonuCarpani { get; set; } = 1.25m;

    /// <summary>
    /// 24 saatlik dilim başına azami ücret tavanı (0 veya negatifse tavan uygulanmaz).
    /// </summary>
    public decimal GunlukTavanUcret { get; set; }

    public int DolulukUyariYuzdesi { get; set; } = 90;

    public bool CokluSubeAktif { get; set; }

    public bool AbonelikAktif { get; set; }

    public string SubeKoduCozumle(string? subeKodu) =>
        string.IsNullOrWhiteSpace(subeKodu)
            ? VarsayilanSubeKodu
            : subeKodu.Trim().ToUpperInvariant();

    public bool SubeKullanilabilirMi(string hedeflenenSube) =>
        CokluSubeAktif || hedeflenenSube.Equals(VarsayilanSubeKodu, StringComparison.OrdinalIgnoreCase);
}
