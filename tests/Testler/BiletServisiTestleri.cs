using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public class BiletServisiTestleri
{
    private static (BiletServisi Servis, SahteDepo<ParkYeri> YerDeposu, SahteDepo<Bilet> BiletDeposu, SahteSaat Saat)
        OrtamKur(IEnumerable<ParkYeri>? yerler = null, OtoparkAyarlari? ayarlar = null)
    {
        var yerDeposu = new SahteDepo<ParkYeri>(yerler);
        var biletDeposu = new SahteDepo<Bilet>();
        var secenekler = Options.Create(ayarlar ?? new OtoparkAyarlari());
        var ucretlendirme = new UcretlendirmeServisi(secenekler);
        var saat = new SahteSaat(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
        var servis = new BiletServisi(
            biletDeposu,
            yerDeposu,
            ucretlendirme,
            secenekler,
            saat,
            NullLogger<BiletServisi>.Instance);

        return (servis, yerDeposu, biletDeposu, saat);
    }

    [Fact]
    public async Task Gecerli_arac_girisi_uygun_yeri_doldurur_ve_aktif_bilet_olusturur()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        var (servis, yerDeposu, _, _) = OrtamKur([yer]);

        Sonuc<Bilet> sonuc = await servis.GirisYapAsync("  03 abc 123 ", AracTipi.Otomobil);

        Bilet bilet = Assert.IsType<Basarili<Bilet>>(sonuc).Deger;
        Assert.Equal("03 ABC 123", bilet.Plaka);
        Assert.True(bilet.AktifMi);
        Assert.Equal(yer.Id, bilet.ParkYeriId);

        IReadOnlyList<ParkYeri> guncelYerler = await yerDeposu.OkuAsync();
        Assert.True(guncelYerler[0].DoluMu);
    }

    [Fact]
    public async Task Iceride_olan_plaka_icin_mukerrer_giris_hatali_doner()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
        ];
        var (servis, _, _, _) = OrtamKur(yerler);

        _ = await servis.GirisYapAsync("34 XYZ 99", AracTipi.Otomobil);
        Sonuc<Bilet> ikinci = await servis.GirisYapAsync("34 xyz 99", AracTipi.Otomobil);

        var hatali = Assert.IsType<Hatali<Bilet>>(ikinci);
        Assert.Contains("zaten otoparkta", hatali.Neden, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Arac_cikisinda_ucret_hesaplanir_bilet_kapanir_ve_park_yeri_bosaltilir()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        var (servis, yerDeposu, _, saat) = OrtamKur([yer]);

        _ = await servis.GirisYapAsync("03 ABC 01", AracTipi.Otomobil);
        saat.Ilerlet(TimeSpan.FromMinutes(90)); // 2 saat -> <=4 kademesi (0.95) -> 2 * 50 * 0.95 = 95

        Sonuc<Bilet> cikisSonucu = await servis.CikisYapAsync("03 abc 01");

        Bilet kapanan = Assert.IsType<Basarili<Bilet>>(cikisSonucu).Deger;
        Assert.False(kapanan.AktifMi);
        Assert.NotNull(kapanan.CikisZamani);
        Assert.Equal(95m, kapanan.HesaplananUcret);

        IReadOnlyList<ParkYeri> guncelYerler = await yerDeposu.OkuAsync();
        Assert.False(guncelYerler[0].DoluMu);
    }

    [Fact]
    public async Task Aktif_bileti_olmayan_plaka_icin_cikis_hatali_doner()
    {
        var (servis, _, _, _) = OrtamKur();

        Sonuc<Bilet> sonuc = await servis.CikisYapAsync("06 YOK 404");

        Assert.IsType<Hatali<Bilet>>(sonuc);
    }

    [Fact]
    public async Task Doluluk_esigi_asildiginda_kapasite_doldu_olayi_tetiklenir()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, true),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
        ];
        var (servis, _, _, _) = OrtamKur(yerler, new OtoparkAyarlari { DolulukUyariYuzdesi = 90 });

        KapasiteDolduOlayi? yakalanan = null;
        servis.KapasiteDoldu += (_, olay) => yakalanan = olay;

        Sonuc<Bilet> sonuc = await servis.GirisYapAsync("03 DOLU 100", AracTipi.Otomobil);

        Assert.IsType<Basarili<Bilet>>(sonuc);
        Assert.NotNull(yakalanan);
        Assert.Equal("SUBE-01", yakalanan.SubeKodu);
        Assert.Equal(100.0d, yakalanan.DolulukOrani);
        Assert.Equal(2, yakalanan.DoluYer);
    }

    [Fact]
    public async Task Gunluk_ciro_raporu_tamamlanan_biletleri_arac_tipine_gore_gruplar()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
        ];
        var (servis, _, _, saat) = OrtamKur(yerler);

        _ = await servis.GirisYapAsync("03 OTO 01", AracTipi.Otomobil);
        _ = await servis.GirisYapAsync("03 SUV 02", AracTipi.Suv);
        saat.Ilerlet(TimeSpan.FromMinutes(40)); // 1 saat: Otomobil 50 TL, SUV 60 TL

        _ = await servis.CikisYapAsync("03 OTO 01");
        _ = await servis.CikisYapAsync("03 SUV 02");

        GunlukCiroOzeti rapor = await servis.GunlukCiroRaporuGetirAsync(new DateOnly(2026, 12, 10));

        Assert.Equal(2, rapor.TamamlananIslemAdedi);
        Assert.Equal(110m, rapor.ToplamCiro);
        Assert.Equal(40.0d, rapor.OrtalamaKalisDakika);
        Assert.Equal(2, rapor.AracTipiDagilimi.Count);
        Assert.Equal(AracTipi.Suv, rapor.AracTipiDagilimi[0].AracTipi);
        Assert.Equal(60m, rapor.AracTipiDagilimi[0].ToplamCiro);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Bos_plaka_ile_giris_veya_cikis_istisna_firlatir(string gecersizPlaka)
    {
        var (servis, _, _, _) = OrtamKur();

        await Assert.ThrowsAsync<ArgumentException>(() => servis.GirisYapAsync(gecersizPlaka, AracTipi.Otomobil));
        await Assert.ThrowsAsync<ArgumentException>(() => servis.CikisYapAsync(gecersizPlaka));
    }
}
