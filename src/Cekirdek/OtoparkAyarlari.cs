namespace Cekirdek;

public sealed class OtoparkAyarlari
{
    public string VarsayilanSubeKodu { get; set; } = "SUBE-01";

    public string VarsayilanBolgeAdi { get; set; } = "Zemin Kat";

    public decimal SaatlikUcret { get; set; } = 50m;

    public int UcretsizDakika { get; set; } = 15;

    public decimal KayipBiletUcreti { get; set; } = 500m;

    public int DolulukUyariYuzdesi { get; set; } = 90;

    public bool CokluSubeAktif { get; set; }

    public bool AbonelikAktif { get; set; }
}
