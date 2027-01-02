using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public class ParkYeriServisiTestleri
{
    private static ParkYeriServisi ServisOlustur(
        IEnumerable<ParkYeri>? baslangic = null,
        OtoparkAyarlari? ayarlar = null)
    {
        var depo = new SahteDepo<ParkYeri>(baslangic);
        var secenekler = Options.Create(ayarlar ?? new OtoparkAyarlari());
        return new ParkYeriServisi(depo, secenekler, NullLogger<ParkYeriServisi>.Instance);
    }

    [Fact]
    public async Task Gecerli_park_yeri_eklendiginde_varsayilan_sube_ve_bolge_ile_kaydedilir()
    {
        ParkYeriServisi servis = ServisOlustur();

        Sonuc<ParkYeri> sonuc = await servis.ParkYeriEkleAsync("a-01", ParkYeriTipi.Standart);

        var basarili = Assert.IsType<Basarili<ParkYeri>>(sonuc);
        Assert.Equal("SUBE-01", basarili.Deger.SubeKodu);
        Assert.Equal("Zemin Kat", basarili.Deger.BolgeAdi);
        Assert.Equal("A-01", basarili.Deger.YerNumarasi);
        Assert.False(basarili.Deger.DoluMu);
    }

    [Fact]
    public async Task Ayni_sube_ve_bolgede_mukerrer_park_yeri_eklemek_hatali_doner()
    {
        ParkYeriServisi servis = ServisOlustur();
        _ = await servis.ParkYeriEkleAsync("A-01", ParkYeriTipi.Standart);

        Sonuc<ParkYeri> ikinci = await servis.ParkYeriEkleAsync("a-01", ParkYeriTipi.Vip);

        var hatali = Assert.IsType<Hatali<ParkYeri>>(ikinci);
        Assert.Contains("zaten kayıtlı", hatali.Neden, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Bos_yer_numarasi_ile_park_yeri_eklemek_istisna_firlatir(string gecersizNumara)
    {
        ParkYeriServisi servis = ServisOlustur();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            servis.ParkYeriEkleAsync(gecersizNumara, ParkYeriTipi.Standart));
    }

    [Fact]
    public async Task Varsayilan_otopark_bos_depoda_on_yer_olusturur_ve_ikinci_cagrida_hatali_doner()
    {
        ParkYeriServisi servis = ServisOlustur();

        Sonuc<int> ilk = await servis.VarsayilanOtoparkiHazirlaAsync();
        Sonuc<int> ikinci = await servis.VarsayilanOtoparkiHazirlaAsync();

        var basarili = Assert.IsType<Basarili<int>>(ilk);
        Assert.Equal(10, basarili.Deger);
        Assert.IsType<Hatali<int>>(ikinci);
    }

    [Fact]
    public async Task Elektrikli_arac_icin_once_elektrikli_yer_secilir_doluysa_standart_yere_dusulur()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "EV-01", ParkYeriTipi.Elektrikli, false),
        ];
        ParkYeriServisi servis = ServisOlustur(yerler);

        Sonuc<ParkYeri> ilkSecim = await servis.UygunYerBulAsync(AracTipi.Elektrikli);
        var ilkYer = Assert.IsType<Basarili<ParkYeri>>(ilkSecim).Deger;
        Assert.Equal("EV-01", ilkYer.YerNumarasi);

        List<ParkYeri> evDoluYerler =
        [
            yerler[0],
            yerler[1] with { DoluMu = true },
        ];
        ParkYeriServisi evDoluServis = ServisOlustur(evDoluYerler);

        Sonuc<ParkYeri> yedekSecim = await evDoluServis.UygunYerBulAsync(AracTipi.Elektrikli);
        var yedekYer = Assert.IsType<Basarili<ParkYeri>>(yedekSecim).Deger;
        Assert.Equal("A-01", yedekYer.YerNumarasi);
    }

    [Fact]
    public async Task Tum_uygun_yerler_doluysa_uygun_yer_bul_hatali_doner()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "E-01", ParkYeriTipi.Engelli, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, true),
        ];
        ParkYeriServisi servis = ServisOlustur(yerler);

        Sonuc<ParkYeri> sonuc = await servis.UygunYerBulAsync(AracTipi.Otomobil);

        Assert.IsType<Hatali<ParkYeri>>(sonuc);
    }

    [Fact]
    public async Task Doluluk_durumu_bos_ve_kismi_dolu_otoparkta_dogru_hesaplanir()
    {
        ParkYeriServisi bosServis = ServisOlustur();
        DolulukOzeti bosOzet = await bosServis.DolulukDurumuGetirAsync();
        Assert.Equal(0, bosOzet.ToplamYer);
        Assert.Equal(0d, bosOzet.DolulukOrani);

        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, true),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "EV-01", ParkYeriTipi.Elektrikli, true),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "V-01", ParkYeriTipi.Vip, false),
        ];
        ParkYeriServisi doluServis = ServisOlustur(yerler);

        DolulukOzeti ozet = await doluServis.DolulukDurumuGetirAsync();
        DolulukOzeti ozet2 = await doluServis.DolulukDurumuGetirAsync();

        Assert.Equal(4, ozet.ToplamYer);
        Assert.Equal(2, ozet.DoluYer);
        Assert.Equal(2, ozet.BosYer);
        Assert.Equal(50.0d, ozet.DolulukOrani);
        Assert.Equal(3, ozet.TipDagilimi.Count);
        Assert.Equal(ozet, ozet2);
        Assert.Equal(ozet.GetHashCode(), ozet2.GetHashCode());
    }

    [Fact]
    public async Task Coklu_sube_kapaliyken_farkli_subeye_yer_eklemek_hatali_doner_acikken_eklenir()
    {
        ParkYeriServisi kapaliServis = ServisOlustur(ayarlar: new OtoparkAyarlari { CokluSubeAktif = false });
        Sonuc<ParkYeri> engellenen = await kapaliServis.ParkYeriEkleAsync("A-01", ParkYeriTipi.Standart, subeKodu: "SUBE-02");
        Assert.IsType<Hatali<ParkYeri>>(engellenen);

        ParkYeriServisi acikServis = ServisOlustur(ayarlar: new OtoparkAyarlari { CokluSubeAktif = true });
        Sonuc<ParkYeri> izinli = await acikServis.ParkYeriEkleAsync("A-01", ParkYeriTipi.Standart, subeKodu: "SUBE-02");
        ParkYeri eklenen = Assert.IsType<Basarili<ParkYeri>>(izinli).Deger;
        Assert.Equal("SUBE-02", eklenen.SubeKodu);
    }

    [Fact]
    public void Plaka_yardimcisi_fazla_bosluklari_temizler_ve_bos_degerleri_dogru_yonetir()
    {
        Assert.Equal("03 ABC 123", PlakaYardimcisi.Duzenle("  03   abc   123 "));
        Assert.Null(PlakaYardimcisi.DuzenleVeyaBos("   "));
        Assert.Null(PlakaYardimcisi.DuzenleVeyaBos(null));
        Assert.Throws<ArgumentException>(() => PlakaYardimcisi.Duzenle("   "));
    }

    [Fact]
    public async Task Tum_yerleri_listele_sube_filtreli_ve_sirali_doner()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-02", "1. Kat", "B-02", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Vip, true),
        ];
        ParkYeriServisi servis = ServisOlustur(yerler);

        IReadOnlyList<ParkYeri> tumu = await servis.TumYerleriListeleAsync();
        IReadOnlyList<ParkYeri> sube1 = await servis.TumYerleriListeleAsync("sube-01");

        Assert.Equal(3, tumu.Count);
        Assert.Equal(["A-01", "A-02", "B-02"], tumu.Select(y => y.YerNumarasi));
        Assert.Equal(2, sube1.Count);
        Assert.All(sube1, y => Assert.Equal("SUBE-01", y.SubeKodu));
    }

    [Fact]
    public async Task Engelli_ve_otomobil_araclar_icin_oncelikli_ve_yedek_yer_secimi_dogru_calisir()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "E-01", ParkYeriTipi.Engelli, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "V-01", ParkYeriTipi.Vip, false),
        ];

        ParkYeriServisi ilkServis = ServisOlustur(yerler);
        Assert.Equal("E-01", Assert.IsType<Basarili<ParkYeri>>(await ilkServis.UygunYerBulAsync(AracTipi.Engelli)).Deger.YerNumarasi);
        Assert.Equal("A-01", Assert.IsType<Basarili<ParkYeri>>(await ilkServis.UygunYerBulAsync(AracTipi.Otomobil)).Deger.YerNumarasi);

        // Engelli ve Standart yerler dolduğunda: Otomobil VIP yere düşer, Engelli için uygun yer kalmaz
        List<ParkYeri> doluYerler =
        [
            yerler[0] with { DoluMu = true },
            yerler[1] with { DoluMu = true },
            yerler[2],
        ];
        ParkYeriServisi yedekServis = ServisOlustur(doluYerler);
        Assert.Equal("V-01", Assert.IsType<Basarili<ParkYeri>>(await yedekServis.UygunYerBulAsync(AracTipi.Otomobil)).Deger.YerNumarasi);
        Assert.IsType<Hatali<ParkYeri>>(await yedekServis.UygunYerBulAsync(AracTipi.Engelli));

        // Yalnızca Engelli yeri doluyken Engelli araç Standart yere düşer
        ParkYeriServisi engelliYedekServis = ServisOlustur([yerler[0], yerler[1] with { DoluMu = true }]);
        Assert.Equal("A-01", Assert.IsType<Basarili<ParkYeri>>(await engelliYedekServis.UygunYerBulAsync(AracTipi.Engelli)).Deger.YerNumarasi);
    }

    [Fact]
    public async Task Gecersiz_enum_ve_iptal_edilmis_token_uygun_istisnalari_firlatir()
    {
        ParkYeriServisi servis = ServisOlustur();
        using var iptalKaynagi = new CancellationTokenSource();
        await iptalKaynagi.CancelAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.ParkYeriEkleAsync("A-01", (ParkYeriTipi)99));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.UygunYerBulAsync((AracTipi)99));
        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            servis.TumYerleriListeleAsync(iptal: iptalKaynagi.Token));
    }
}
