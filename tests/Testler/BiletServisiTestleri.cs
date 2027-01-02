using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public class BiletServisiTestleri
{
    private sealed class TestOrtami(
        BiletServisi servis,
        AbonelikServisi abonelikServisi,
        SahteDepo<ParkYeri> yerDeposu,
        SahteDepo<Odeme> odemeDeposu,
        SahteSaat saat) : IDisposable
    {
        public BiletServisi Servis { get; } = servis;

        public AbonelikServisi AbonelikServisi { get; } = abonelikServisi;

        public SahteDepo<ParkYeri> YerDeposu { get; } = yerDeposu;

        public SahteDepo<Odeme> OdemeDeposu { get; } = odemeDeposu;

        public SahteSaat Saat { get; } = saat;

        public void Dispose() => Servis.Dispose();
    }

    private static TestOrtami OrtamKur(IEnumerable<ParkYeri>? yerler = null, OtoparkAyarlari? ayarlar = null)
    {
        var yerDeposu = new SahteDepo<ParkYeri>(yerler);
        var biletDeposu = new SahteDepo<Bilet>();
        var odemeDeposu = new SahteDepo<Odeme>();
        var abonelikDeposu = new SahteDepo<Abonelik>();
        var secenekler = Options.Create(ayarlar ?? new OtoparkAyarlari());
        var ucretlendirme = new UcretlendirmeServisi(secenekler);
        var saat = new SahteSaat(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero));
        var odemeServisi = new OdemeServisi(odemeDeposu, saat, NullLogger<OdemeServisi>.Instance);
        var abonelikServisi = new AbonelikServisi(abonelikDeposu, secenekler, saat, NullLogger<AbonelikServisi>.Instance);
        var servis = new BiletServisi(
            biletDeposu,
            yerDeposu,
            ucretlendirme,
            odemeServisi,
            abonelikServisi,
            secenekler,
            saat,
            NullLogger<BiletServisi>.Instance);

        return new TestOrtami(servis, abonelikServisi, yerDeposu, odemeDeposu, saat);
    }

    [Fact]
    public async Task Gecerli_arac_girisi_uygun_yeri_doldurur_ve_aktif_bilet_olusturur()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        using TestOrtami ortam = OrtamKur([yer]);

        Sonuc<Bilet> sonuc = await ortam.Servis.GirisYapAsync("  03 abc 123 ", AracTipi.Otomobil);

        Bilet bilet = Assert.IsType<Basarili<Bilet>>(sonuc).Deger;
        Assert.Equal("03 ABC 123", bilet.Plaka);
        Assert.True(bilet.AktifMi);
        Assert.Equal(yer.Id, bilet.ParkYeriId);

        IReadOnlyList<ParkYeri> guncelYerler = await ortam.YerDeposu.OkuAsync();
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
        using TestOrtami ortam = OrtamKur(yerler);

        _ = await ortam.Servis.GirisYapAsync("34 XYZ 99", AracTipi.Otomobil);
        Sonuc<Bilet> ikinci = await ortam.Servis.GirisYapAsync("34 xyz 99", AracTipi.Otomobil);

        var hatali = Assert.IsType<Hatali<Bilet>>(ikinci);
        Assert.Contains("zaten otoparkta", hatali.Neden, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Arac_cikisinda_ucret_hesaplanir_odeme_kaydedilir_ve_park_yeri_bosaltilir()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        using TestOrtami ortam = OrtamKur([yer]);

        _ = await ortam.Servis.GirisYapAsync("03 ABC 01", AracTipi.Otomobil);
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(90)); // 2 saat -> <=4 kademesi (0.95) -> 2 * 50 * 0.95 = 95

        Sonuc<CikisMakbuzu> cikisSonucu = await ortam.Servis.CikisYapAsync("03 abc 01", OdemeYontemi.KrediKarti);

        CikisMakbuzu makbuz = Assert.IsType<Basarili<CikisMakbuzu>>(cikisSonucu).Deger;
        Assert.False(makbuz.Bilet.AktifMi);
        Assert.False(makbuz.Bilet.KayipBiletMi);
        Assert.NotNull(makbuz.Bilet.CikisZamani);
        Assert.Equal(95m, makbuz.Bilet.HesaplananUcret);
        Assert.Equal(95m, makbuz.Odeme.Tutar);
        Assert.Equal(OdemeYontemi.KrediKarti, makbuz.Odeme.Yontem);

        IReadOnlyList<ParkYeri> guncelYerler = await ortam.YerDeposu.OkuAsync();
        Assert.False(guncelYerler[0].DoluMu);

        IReadOnlyList<Odeme> odemeler = await ortam.OdemeDeposu.OkuAsync();
        Assert.Single(odemeler);
    }

    [Fact]
    public async Task Kayip_bilet_cikisinda_tavan_ucret_uygulanir_ve_kayip_isaretlenir()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        using TestOrtami ortam = OrtamKur([yer], new OtoparkAyarlari { KayipBiletUcreti = 500m });

        _ = await ortam.Servis.GirisYapAsync("03 KYP 01", AracTipi.Otomobil);
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(30));

        Sonuc<CikisMakbuzu> cikisSonucu = await ortam.Servis.CikisYapAsync("03 KYP 01", OdemeYontemi.Nakit, kayipBiletMi: true);

        CikisMakbuzu makbuz = Assert.IsType<Basarili<CikisMakbuzu>>(cikisSonucu).Deger;
        Assert.True(makbuz.Bilet.KayipBiletMi);
        Assert.Equal(500m, makbuz.Bilet.HesaplananUcret);
        Assert.Equal(500m, makbuz.Odeme.Tutar);
    }

    [Fact]
    public async Task Aktif_abonelik_varsa_cikista_plan_indirimi_otomatik_uygulanir()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
        ];
        using TestOrtami ortam = OrtamKur(
            yerler,
            new OtoparkAyarlari { AbonelikAktif = true, SaatlikUcret = 50m });

        _ = await ortam.AbonelikServisi.AbonelikOlusturAsync("03 VIP 01", "Ali", AbonelikPlani.Vip);
        _ = await ortam.AbonelikServisi.AbonelikOlusturAsync("03 AYL 02", "Ayşe", AbonelikPlani.Aylik);

        _ = await ortam.Servis.GirisYapAsync("03 VIP 01", AracTipi.Otomobil);
        _ = await ortam.Servis.GirisYapAsync("03 AYL 02", AracTipi.Otomobil);
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(45)); // 1 saat normal ücret = 50 TL

        CikisMakbuzu vipMakbuz = Assert.IsType<Basarili<CikisMakbuzu>>(
            await ortam.Servis.CikisYapAsync("03 VIP 01", OdemeYontemi.Abonelik)).Deger;
        CikisMakbuzu aylikMakbuz = Assert.IsType<Basarili<CikisMakbuzu>>(
            await ortam.Servis.CikisYapAsync("03 AYL 02", OdemeYontemi.KrediKarti)).Deger;

        Assert.Equal(0m, vipMakbuz.Bilet.HesaplananUcret);
        Assert.Equal(1.00m, vipMakbuz.UygulananIndirimOrani);
        Assert.Equal(25m, aylikMakbuz.Bilet.HesaplananUcret);
        Assert.Equal(0.50m, aylikMakbuz.UygulananIndirimOrani);
    }

    [Fact]
    public async Task Aktif_aboneligi_olmayan_arac_abonelik_odeme_yontemiyle_cikis_yapamaz()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        using TestOrtami ortam = OrtamKur([yer], new OtoparkAyarlari { AbonelikAktif = true });

        _ = await ortam.Servis.GirisYapAsync("03 NORMAL 01", AracTipi.Otomobil);
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(30));

        Sonuc<CikisMakbuzu> sonuc = await ortam.Servis.CikisYapAsync("03 NORMAL 01", OdemeYontemi.Abonelik);

        Assert.IsType<Hatali<CikisMakbuzu>>(sonuc);
        Assert.True((await ortam.YerDeposu.OkuAsync())[0].DoluMu); // park yeri boşaltılmamalı
    }

    [Fact]
    public async Task Coklu_sube_kapaliyken_farkli_subeye_giris_hatali_doner_acikken_kabul_edilir()
    {
        ParkYeri sube2Yer = new(Guid.NewGuid(), "SUBE-02", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);

        using TestOrtami kapaliOrtam = OrtamKur([sube2Yer], new OtoparkAyarlari { CokluSubeAktif = false });
        Sonuc<Bilet> engellenen = await kapaliOrtam.Servis.GirisYapAsync("03 SUBE 02", AracTipi.Otomobil, subeKodu: "SUBE-02");
        Assert.IsType<Hatali<Bilet>>(engellenen);

        using TestOrtami acikOrtam = OrtamKur([sube2Yer], new OtoparkAyarlari { CokluSubeAktif = true });
        Sonuc<Bilet> izinli = await acikOrtam.Servis.GirisYapAsync("03 SUBE 02", AracTipi.Otomobil, subeKodu: "SUBE-02");
        Bilet bilet = Assert.IsType<Basarili<Bilet>>(izinli).Deger;
        Assert.Equal("SUBE-02", bilet.SubeKodu);
    }

    [Fact]
    public async Task Aktif_bileti_olmayan_plaka_icin_cikis_hatali_doner()
    {
        using TestOrtami ortam = OrtamKur();

        Sonuc<CikisMakbuzu> sonuc = await ortam.Servis.CikisYapAsync("06 YOK 404");

        Assert.IsType<Hatali<CikisMakbuzu>>(sonuc);
    }

    [Fact]
    public async Task Doluluk_esigi_asildiginda_kapasite_doldu_olayi_tetiklenir()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, true),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
        ];
        using TestOrtami ortam = OrtamKur(yerler, new OtoparkAyarlari { DolulukUyariYuzdesi = 90 });

        KapasiteDolduOlayi? yakalanan = null;
        ortam.Servis.KapasiteDoldu += (_, olay) => yakalanan = olay;

        Sonuc<Bilet> sonuc = await ortam.Servis.GirisYapAsync("03 DOLU 100", AracTipi.Otomobil);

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
        using TestOrtami ortam = OrtamKur(yerler);

        _ = await ortam.Servis.GirisYapAsync("03 OTO 01", AracTipi.Otomobil);
        _ = await ortam.Servis.GirisYapAsync("03 SUV 02", AracTipi.Suv);
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(40)); // 1 saat: Otomobil 50 TL, SUV 60 TL

        _ = await ortam.Servis.CikisYapAsync("03 OTO 01");
        _ = await ortam.Servis.CikisYapAsync("03 SUV 02");

        GunlukCiroOzeti rapor = await ortam.Servis.GunlukCiroRaporuGetirAsync(new DateOnly(2026, 12, 10));
        GunlukCiroOzeti rapor2 = await ortam.Servis.GunlukCiroRaporuGetirAsync(new DateOnly(2026, 12, 10));

        Assert.Equal(2, rapor.TamamlananIslemAdedi);
        Assert.Equal(110m, rapor.ToplamCiro);
        Assert.Equal(40.0d, rapor.OrtalamaKalisDakika);
        Assert.Equal(2, rapor.AracTipiDagilimi.Count);
        Assert.Equal(AracTipi.Suv, rapor.AracTipiDagilimi[0].AracTipi);
        Assert.Equal(60m, rapor.AracTipiDagilimi[0].ToplamCiro);
        Assert.Equal(rapor, rapor2);
        Assert.Equal(rapor.GetHashCode(), rapor2.GetHashCode());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Bos_plaka_ile_giris_veya_cikis_istisna_firlatir(string gecersizPlaka)
    {
        using TestOrtami ortam = OrtamKur();

        await Assert.ThrowsAsync<ArgumentException>(() => ortam.Servis.GirisYapAsync(gecersizPlaka, AracTipi.Otomobil));
        await Assert.ThrowsAsync<ArgumentException>(() => ortam.Servis.CikisYapAsync(gecersizPlaka));
    }

    [Fact]
    public async Task Gecersiz_odeme_yontemi_ile_cikis_istisna_firlatir()
    {
        using TestOrtami ortam = OrtamKur();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ortam.Servis.CikisYapAsync("03 ABC 01", (OdemeYontemi)99));
    }

    [Fact]
    public async Task Anlik_ucret_sorgulama_bileti_kapatmadan_sure_ve_abonelik_indirimli_tutari_doner()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        using TestOrtami ortam = OrtamKur(
            [yer],
            new OtoparkAyarlari { AbonelikAktif = true, SaatlikUcret = 80m });

        _ = await ortam.AbonelikServisi.AbonelikOlusturAsync("03 SOR 01", "Zeynep", AbonelikPlani.Aylik); // %50 indirim
        _ = await ortam.Servis.GirisYapAsync("03 SOR 01", AracTipi.Otomobil);
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(45));

        Sonuc<AnlikUcretOzeti> bulunan = await ortam.Servis.AnlikUcretSorgulaAsync("03 sor 01");
        Sonuc<AnlikUcretOzeti> bulunmayan = await ortam.Servis.AnlikUcretSorgulaAsync("06 YOK 99");

        AnlikUcretOzeti ozet = Assert.IsType<Basarili<AnlikUcretOzeti>>(bulunan).Deger;
        Assert.Equal("03 SOR 01", ozet.Plaka);
        Assert.Equal(45.0d, ozet.GecenDakika);
        Assert.Equal(40m, ozet.TahminiUcret); // 80 TL * %50 = 40 TL
        Assert.Equal(AbonelikPlani.Aylik, ozet.AktifAbonelikPlani);
        Assert.True((await ortam.YerDeposu.OkuAsync())[0].DoluMu); // park yeri hala dolu
        Assert.IsType<Hatali<AnlikUcretOzeti>>(bulunmayan);
    }

    [Fact]
    public async Task Tek_bos_yer_icin_eszamanli_on_giris_isteginden_yalnizca_biri_basarili_olur()
    {
        var gecikme = TimeSpan.FromMilliseconds(10);
        var yerDeposu = new SahteDepo<ParkYeri>(
            [new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false)],
            gecikme);
        var biletDeposu = new SahteDepo<Bilet>(gecikme: gecikme);
        var odemeDeposu = new SahteDepo<Odeme>();
        var abonelikDeposu = new SahteDepo<Abonelik>();
        var secenekler = Options.Create(new OtoparkAyarlari());
        var saat = new SahteSaat(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));

        using var servis = new BiletServisi(
            biletDeposu,
            yerDeposu,
            new UcretlendirmeServisi(secenekler),
            new OdemeServisi(odemeDeposu, saat, NullLogger<OdemeServisi>.Instance),
            new AbonelikServisi(abonelikDeposu, secenekler, saat, NullLogger<AbonelikServisi>.Instance),
            secenekler,
            saat,
            NullLogger<BiletServisi>.Instance);

        Sonuc<Bilet>[] sonuclar = await Task.WhenAll(
            Enumerable.Range(1, 10)
                .Select(i => servis.GirisYapAsync($"03 YRS {i:D2}", AracTipi.Otomobil)))
            .WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, sonuclar.Count(s => s is Basarili<Bilet>));
        Assert.Equal(9, sonuclar.Count(s => s is Hatali<Bilet>));
        Assert.Single(await biletDeposu.OkuAsync());
    }

    [Fact]
    public async Task Aktif_biletleri_listele_kapananlari_haric_tutar_subeye_gore_filtreler_ve_siralar()
    {
        List<ParkYeri> yerler =
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-02", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), "SUBE-02", "1. Kat", "B-01", ParkYeriTipi.Standart, false),
        ];
        using TestOrtami ortam = OrtamKur(yerler, new OtoparkAyarlari { CokluSubeAktif = true });

        _ = await ortam.Servis.GirisYapAsync("03 A 01", AracTipi.Otomobil, "SUBE-01");
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(10));
        _ = await ortam.Servis.GirisYapAsync("03 A 02", AracTipi.Suv, "SUBE-01");
        ortam.Saat.Ilerlet(TimeSpan.FromMinutes(10));
        _ = await ortam.Servis.GirisYapAsync("03 B 01", AracTipi.Elektrikli, "SUBE-02");
        _ = await ortam.Servis.CikisYapAsync("03 A 01"); // kapatıldı -> aktif listeden düşmeli

        IReadOnlyList<Bilet> tumAktifler = await ortam.Servis.AktifBiletleriListeleAsync();
        IReadOnlyList<Bilet> sube1Aktifler = await ortam.Servis.AktifBiletleriListeleAsync("sube-01");

        Assert.Equal(["03 A 02", "03 B 01"], tumAktifler.Select(b => b.Plaka));
        Assert.Single(sube1Aktifler);
        Assert.Equal("03 A 02", sube1Aktifler[0].Plaka);
    }

    [Fact]
    public async Task Iptal_edilmis_token_ile_bilet_islemleri_operation_canceled_exception_firlatir()
    {
        using TestOrtami ortam = OrtamKur();
        using var iptalKaynagi = new CancellationTokenSource();
        await iptalKaynagi.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ortam.Servis.GirisYapAsync("03 IPT 01", AracTipi.Otomobil, iptal: iptalKaynagi.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ortam.Servis.AktifBiletleriListeleAsync(iptal: iptalKaynagi.Token));
    }
}
