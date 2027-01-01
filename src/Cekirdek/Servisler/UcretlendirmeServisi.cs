using Cekirdek.Modeller;
using Microsoft.Extensions.Options;

namespace Cekirdek.Servisler;

/// <summary>
/// Seçili ücret stratejisi üzerinden hesaplanan baz tutara abonelik indirimi
/// ve kayıp bilet kurallarını uygulayan orkestrasyon servisi.
/// </summary>
public sealed class UcretlendirmeServisi(
    IOptions<OtoparkAyarlari> ayarSecenekleri,
    IUcretStratejisi? strateji = null)
{
    private readonly OtoparkAyarlari _ayarlar = (ayarSecenekleri ?? throw new ArgumentNullException(nameof(ayarSecenekleri))).Value;
    private readonly IUcretStratejisi _strateji = strateji ?? new StandartTarifeStratejisi(ayarSecenekleri);

    public decimal Hesapla(
        DateTimeOffset girisZamani,
        DateTimeOffset cikisZamani,
        AracTipi aracTipi,
        bool kayipBiletMi = false,
        decimal abonelikIndirimOrani = 0m)
    {
        if (abonelikIndirimOrani is < 0m or > 1m)
            throw new ArgumentOutOfRangeException(nameof(abonelikIndirimOrani), abonelikIndirimOrani, "Abonelik indirim oranı 0 ile 1 arasında olmalıdır.");

        decimal normalTutar = _strateji.BazUcretHesapla(girisZamani, cikisZamani, aracTipi);
        decimal indirimliTutar = Math.Round(normalTutar * (1m - abonelikIndirimOrani), 2, MidpointRounding.AwayFromZero);

        return kayipBiletMi
            ? Math.Max(indirimliTutar, _ayarlar.KayipBiletUcreti)
            : indirimliTutar;
    }
}
