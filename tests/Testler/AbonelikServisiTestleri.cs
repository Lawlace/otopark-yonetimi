using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public class AbonelikServisiTestleri
{
    private static (AbonelikServisi Servis, SahteDepo<Abonelik> Depo, SahteSaat Saat) OrtamKur(
        bool abonelikAktif = true)
    {
        var depo = new SahteDepo<Abonelik>();
        var ayarlar = Options.Create(new OtoparkAyarlari { AbonelikAktif = abonelikAktif });
        var saat = new SahteSaat(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        var servis = new AbonelikServisi(depo, ayarlar, saat, NullLogger<AbonelikServisi>.Instance);
        return (servis, depo, saat);
    }

    [Fact]
    public async Task Abonelik_modulu_kapaliyken_olusturma_ve_iptal_hatali_doner()
    {
        var (servis, _, _) = OrtamKur(abonelikAktif: false);

        Sonuc<Abonelik> olusturma = await servis.AbonelikOlusturAsync("03 VIP 01", "Ali Yılmaz", AbonelikPlani.Vip);
        Sonuc<Abonelik> iptal = await servis.AbonelikIptalEtAsync("03 VIP 01");
        Abonelik? aktif = await servis.AktifAbonelikBulAsync("03 VIP 01");

        Assert.IsType<Hatali<Abonelik>>(olusturma);
        Assert.IsType<Hatali<Abonelik>>(iptal);
        Assert.Null(aktif);
    }

    [Theory]
    [InlineData(AbonelikPlani.Aylik, 0.50, 30)]
    [InlineData(AbonelikPlani.Yillik, 0.75, 365)]
    [InlineData(AbonelikPlani.Vip, 1.00, 365)]
    public async Task Gecerli_abonelik_plana_gore_indirim_ve_bitis_tarihi_ile_olusturulur(
        AbonelikPlani plan,
        decimal beklenenIndirim,
        int beklenenGun)
    {
        var (servis, depo, saat) = OrtamKur();

        Sonuc<Abonelik> sonuc = await servis.AbonelikOlusturAsync("  03 abc 99 ", "Ayşe Kaya", plan);

        Abonelik abonelik = Assert.IsType<Basarili<Abonelik>>(sonuc).Deger;
        Assert.Equal("03 ABC 99", abonelik.Plaka);
        Assert.Equal("Ayşe Kaya", abonelik.MusteriAdi);
        Assert.Equal(beklenenIndirim, abonelik.IndirimOrani);
        Assert.Equal(saat.GetUtcNow().AddDays(beklenenGun), abonelik.BitisTarihi);
        Assert.True(abonelik.AktifMi);

        IReadOnlyList<Abonelik> kayitlar = await depo.OkuAsync();
        Assert.Single(kayitlar);
    }

    [Fact]
    public async Task Ayni_plakada_aktif_abonelik_varken_ikinci_abonelik_hatali_doner()
    {
        var (servis, _, _) = OrtamKur();
        _ = await servis.AbonelikOlusturAsync("03 ABC 01", "Ali", AbonelikPlani.Aylik);

        Sonuc<Abonelik> ikinci = await servis.AbonelikOlusturAsync("03 abc 01", "Ali", AbonelikPlani.Vip);

        Assert.IsType<Hatali<Abonelik>>(ikinci);
    }

    [Fact]
    public async Task Suresi_dolan_abonelik_aktif_olarak_donmez()
    {
        var (servis, _, saat) = OrtamKur();
        _ = await servis.AbonelikOlusturAsync("03 ABC 01", "Ali", AbonelikPlani.Aylik);

        saat.Ilerlet(TimeSpan.FromDays(31));

        Abonelik? bulunan = await servis.AktifAbonelikBulAsync("03 ABC 01");
        Assert.Null(bulunan);
    }

    [Fact]
    public async Task Aktif_abonelik_iptal_edilir_ve_ikinci_iptal_hatali_doner()
    {
        var (servis, _, _) = OrtamKur();
        _ = await servis.AbonelikOlusturAsync("03 VIP 01", "Mehmet", AbonelikPlani.Vip);

        Sonuc<Abonelik> ilkIptal = await servis.AbonelikIptalEtAsync("03 vip 01");
        Sonuc<Abonelik> ikinciIptal = await servis.AbonelikIptalEtAsync("03 VIP 01");

        Abonelik iptalEdilen = Assert.IsType<Basarili<Abonelik>>(ilkIptal).Deger;
        Assert.False(iptalEdilen.AktifMi);
        Assert.IsType<Hatali<Abonelik>>(ikinciIptal);
    }

    [Fact]
    public async Task Gecersiz_abonelik_argumanlari_istisna_firlatir()
    {
        var (servis, _, _) = OrtamKur();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            servis.AbonelikOlusturAsync("   ", "Ali", AbonelikPlani.Aylik));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            servis.AbonelikOlusturAsync("03 ABC 01", "", AbonelikPlani.Aylik));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.AbonelikOlusturAsync("03 ABC 01", "Ali", (AbonelikPlani)99));
    }

    [Fact]
    public async Task Plan_bazli_ozet_yalnizca_aktif_ve_gecerli_abonelikleri_gruplar()
    {
        var (servis, _, saat) = OrtamKur();

        _ = await servis.AbonelikOlusturAsync("03 A 01", "M1", AbonelikPlani.Aylik);
        _ = await servis.AbonelikOlusturAsync("03 A 02", "M2", AbonelikPlani.Vip);
        _ = await servis.AbonelikOlusturAsync("03 A 03", "M3", AbonelikPlani.Vip);
        _ = await servis.AbonelikOlusturAsync("03 A 04", "M4", AbonelikPlani.Yillik);
        _ = await servis.AbonelikIptalEtAsync("03 A 04"); // iptal edildi -> hariç

        saat.Ilerlet(TimeSpan.FromDays(35)); // Aylik (30 gün) süresi doldu -> hariç, 2 VIP (365 gün) aktif

        IReadOnlyList<AbonelikPlanOzeti> ozet = await servis.PlanBazliOzetGetirAsync();

        Assert.Single(ozet);
        Assert.Equal(AbonelikPlani.Vip, ozet[0].Plan);
        Assert.Equal(2, ozet[0].AktifAdet);
    }

    [Fact]
    public async Task Aktif_abonelikleri_listele_kapali_modulde_bos_doner_acikken_gecerlileri_siralar()
    {
        var (kapaliServis, _, _) = OrtamKur(abonelikAktif: false);
        Assert.Empty(await kapaliServis.AktifAbonelikleriListeleAsync());
        Assert.Empty(await kapaliServis.PlanBazliOzetGetirAsync());

        var (servis, _, saat) = OrtamKur(abonelikAktif: true);
        _ = await servis.AbonelikOlusturAsync("03 YIL 01", "M1", AbonelikPlani.Yillik); // 365 gün
        _ = await servis.AbonelikOlusturAsync("03 AYL 01", "M2", AbonelikPlani.Aylik);  // 30 gün (daha erken biter)
        _ = await servis.AbonelikOlusturAsync("03 IPT 01", "M3", AbonelikPlani.Vip);
        _ = await servis.AbonelikIptalEtAsync("03 IPT 01");

        IReadOnlyList<Abonelik> aktifler = await servis.AktifAbonelikleriListeleAsync();

        Assert.Equal(["03 AYL 01", "03 YIL 01"], aktifler.Select(a => a.Plaka));
        Assert.False(aktifler[0].GecerliMi(saat.GetUtcNow().AddDays(-1))); // başlangıçtan önce geçersiz
        Assert.True(aktifler[0].GecerliMi(saat.GetUtcNow()));
    }
}
