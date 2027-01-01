using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public class BiletServisiTestleri
{
    private static (
        BiletServisi Servis,
        AbonelikServisi AbonelikServisi,
        SahteDepo<ParkYeri> YerDeposu,
        SahteDepo<Bilet> BiletDeposu,
        SahteDepo<Odeme> OdemeDeposu,
        SahteSaat Saat)
        OrtamKur(IEnumerable<ParkYeri>? yerler = null, OtoparkAyarlari? ayarlar = null)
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

        return (servis, abonelikServisi, yerDeposu, biletDeposu, odemeDeposu, saat);
    }

    [Fact]
    public async Task Gecerli_arac_girisi_uygun_yeri_doldurur_ve_aktif_bilet_olusturur()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        var (servis, _, yerDeposu, _, _, _) = OrtamKur([yer]);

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
        var (servis, _, _, _, _, _) = OrtamKur(yerler);

        _ = await servis.GirisYapAsync("34 XYZ 99", AracTipi.Otomobil);
        Sonuc<Bilet> ikinci = await servis.GirisYapAsync("34 xyz 99", AracTipi.Otomobil);

        var hatali = Assert.IsType<Hatali<Bilet>>(ikinci);
        Assert.Contains("zaten otoparkta", hatali.Neden, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Arac_cikisinda_ucret_hesaplanir_odeme_kaydedilir_ve_park_yeri_bosaltilir()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        var (servis, _, yerDeposu, _, odemeDeposu, saat) = OrtamKur([yer]);

        _ = await servis.GirisYapAsync("03 ABC 01", AracTipi.Otomobil);
        saat.Ilerlet(TimeSpan.FromMinutes(90)); // 2 saat -> <=4 kademesi (0.95) -> 2 * 50 * 0.95 = 95

        Sonuc<CikisMakbuzu> cikisSonucu = await servis.CikisYapAsync("03 abc 01", OdemeYontemi.KrediKarti);

        CikisMakbuzu makbuz = Assert.IsType<Basarili<CikisMakbuzu>>(cikisSonucu).Deger;
        Assert.False(makbuz.Bilet.AktifMi);
        Assert.False(makbuz.Bilet.KayipBiletMi);
        Assert.NotNull(makbuz.Bilet.CikisZamani);
        Assert.Equal(95m, makbuz.Bilet.HesaplananUcret);
        Assert.Equal(95m, makbuz.Odeme.Tutar);
        Assert.Equal(OdemeYontemi.KrediKarti, makbuz.Odeme.Yontem);

        IReadOnlyList<ParkYeri> guncelYerler = await yerDeposu.OkuAsync();
        Assert.False(guncelYerler[0].DoluMu);

        IReadOnlyList<Odeme> odemeler = await odemeDeposu.OkuAsync();
        Assert.Single(odemeler);
    }

    [Fact]
    public async Task Kayip_bilet_cikisinda_tavan_ucret_uygulanir_ve_kayip_isaretlenir()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        var (servis, _, _, _, _, saat) = OrtamKur([yer], new OtoparkAyarlari { KayipBiletUcreti = 500m });

        _ = await servis.GirisYapAsync("03 KYP 01", AracTipi.Otomobil);
        saat.Ilerlet(TimeSpan.FromMinutes(30));

        Sonuc<CikisMakbuzu> cikisSonucu = await servis.CikisYapAsync("03 KYP 01", OdemeYontemi.Nakit, kayipBiletMi: true);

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
        var (servis, abonelikServisi, _, _, _, saat) = OrtamKur(
            yerler,
            new OtoparkAyarlari { AbonelikAktif = true, SaatlikUcret = 50m });

        _ = await abonelikServisi.AbonelikOlusturAsync("03 VIP 01", "Ali", AbonelikPlani.Vip);
        _ = await abonelikServisi.AbonelikOlusturAsync("03 AYL 02", "Ayşe", AbonelikPlani.Aylik);

        _ = await servis.GirisYapAsync("03 VIP 01", AracTipi.Otomobil);
        _ = await servis.GirisYapAsync("03 AYL 02", AracTipi.Otomobil);
        saat.Ilerlet(TimeSpan.FromMinutes(45)); // 1 saat normal ücret = 50 TL

        CikisMakbuzu vipMakbuz = Assert.IsType<Basarili<CikisMakbuzu>>(
            await servis.CikisYapAsync("03 VIP 01", OdemeYontemi.Abonelik)).Deger;
        CikisMakbuzu aylikMakbuz = Assert.IsType<Basarili<CikisMakbuzu>>(
            await servis.CikisYapAsync("03 AYL 02", OdemeYontemi.KrediKarti)).Deger;

        Assert.Equal(0m, vipMakbuz.Bilet.HesaplananUcret);
        Assert.Equal(1.00m, vipMakbuz.UygulananIndirimOrani);
        Assert.Equal(25m, aylikMakbuz.Bilet.HesaplananUcret);
        Assert.Equal(0.50m, aylikMakbuz.UygulananIndirimOrani);
    }

    [Fact]
    public async Task Aktif_aboneligi_olmayan_arac_abonelik_odeme_yontemiyle_cikis_yapamaz()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        var (servis, _, yerDeposu, _, _, saat) = OrtamKur([yer], new OtoparkAyarlari { AbonelikAktif = true });

        _ = await servis.GirisYapAsync("03 NORMAL 01", AracTipi.Otomobil);
        saat.Ilerlet(TimeSpan.FromMinutes(30));

        Sonuc<CikisMakbuzu> sonuc = await servis.CikisYapAsync("03 NORMAL 01", OdemeYontemi.Abonelik);

        Assert.IsType<Hatali<CikisMakbuzu>>(sonuc);
        Assert.True((await yerDeposu.OkuAsync())[0].DoluMu); // park yeri boşaltılmamalı
    }

    [Fact]
    public async Task Coklu_sube_kapaliyken_farkli_subeye_giris_hatali_doner_acikken_kabul_edilir()
    {
        ParkYeri sube2Yer = new(Guid.NewGuid(), "SUBE-02", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);

        var (kapaliServis, _, _, _, _, _) = OrtamKur([sube2Yer], new OtoparkAyarlari { CokluSubeAktif = false });
        Sonuc<Bilet> engellenen = await kapaliServis.GirisYapAsync("03 SUBE 02", AracTipi.Otomobil, subeKodu: "SUBE-02");
        Assert.IsType<Hatali<Bilet>>(engellenen);

        var (acikServis, _, _, _, _, _) = OrtamKur([sube2Yer], new OtoparkAyarlari { CokluSubeAktif = true });
        Sonuc<Bilet> izinli = await acikServis.GirisYapAsync("03 SUBE 02", AracTipi.Otomobil, subeKodu: "SUBE-02");
        Bilet bilet = Assert.IsType<Basarili<Bilet>>(izinli).Deger;
        Assert.Equal("SUBE-02", bilet.SubeKodu);
    }

    [Fact]
    public async Task Aktif_bileti_olmayan_plaka_icin_cikis_hatali_doner()
    {
        var (servis, _, _, _, _, _) = OrtamKur();

        Sonuc<CikisMakbuzu> sonuc = await servis.CikisYapAsync("06 YOK 404");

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
        var (servis, _, _, _, _, _) = OrtamKur(yerler, new OtoparkAyarlari { DolulukUyariYuzdesi = 90 });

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
        var (servis, _, _, _, _, saat) = OrtamKur(yerler);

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
        var (servis, _, _, _, _, _) = OrtamKur();

        await Assert.ThrowsAsync<ArgumentException>(() => servis.GirisYapAsync(gecersizPlaka, AracTipi.Otomobil));
        await Assert.ThrowsAsync<ArgumentException>(() => servis.CikisYapAsync(gecersizPlaka));
    }

    [Fact]
    public async Task Gecersiz_odeme_yontemi_ile_cikis_istisna_firlatir()
    {
        var (servis, _, _, _, _, _) = OrtamKur();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.CikisYapAsync("03 ABC 01", (OdemeYontemi)99));
    }

    [Fact]
    public async Task Anlik_ucret_sorgulama_bileti_kapatmadan_sure_ve_abonelik_indirimli_tutari_doner()
    {
        ParkYeri yer = new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false);
        var (servis, abonelikServisi, yerDeposu, _, _, saat) = OrtamKur(
            [yer],
            new OtoparkAyarlari { AbonelikAktif = true, SaatlikUcret = 80m });

        _ = await abonelikServisi.AbonelikOlusturAsync("03 SOR 01", "Zeynep", AbonelikPlani.Aylik); // %50 indirim
        _ = await servis.GirisYapAsync("03 SOR 01", AracTipi.Otomobil);
        saat.Ilerlet(TimeSpan.FromMinutes(45));

        Sonuc<AnlikUcretOzeti> bulunan = await servis.AnlikUcretSorgulaAsync("03 sor 01");
        Sonuc<AnlikUcretOzeti> bulunmayan = await servis.AnlikUcretSorgulaAsync("06 YOK 99");

        AnlikUcretOzeti ozet = Assert.IsType<Basarili<AnlikUcretOzeti>>(bulunan).Deger;
        Assert.Equal("03 SOR 01", ozet.Plaka);
        Assert.Equal(45.0d, ozet.GecenDakika);
        Assert.Equal(40m, ozet.TahminiUcret); // 80 TL * %50 = 40 TL
        Assert.Equal(AbonelikPlani.Aylik, ozet.AktifAbonelikPlani);
        Assert.True((await yerDeposu.OkuAsync())[0].DoluMu); // park yeri hala dolu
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
        var (servis, _, _, _, _, saat) = OrtamKur(yerler, new OtoparkAyarlari { CokluSubeAktif = true });

        _ = await servis.GirisYapAsync("03 A 01", AracTipi.Otomobil, "SUBE-01");
        saat.Ilerlet(TimeSpan.FromMinutes(10));
        _ = await servis.GirisYapAsync("03 A 02", AracTipi.Suv, "SUBE-01");
        saat.Ilerlet(TimeSpan.FromMinutes(10));
        _ = await servis.GirisYapAsync("03 B 01", AracTipi.Elektrikli, "SUBE-02");
        _ = await servis.CikisYapAsync("03 A 01"); // kapatıldı -> aktif listeden düşmeli

        IReadOnlyList<Bilet> tumAktifler = await servis.AktifBiletleriListeleAsync();
        IReadOnlyList<Bilet> sube1Aktifler = await servis.AktifBiletleriListeleAsync("sube-01");

        Assert.Equal(["03 A 02", "03 B 01"], tumAktifler.Select(b => b.Plaka));
        Assert.Single(sube1Aktifler);
        Assert.Equal("03 A 02", sube1Aktifler[0].Plaka);
    }

    [Fact]
    public async Task Iptal_edilmis_token_ile_bilet_islemleri_operation_canceled_exception_firlatir()
    {
        var (servis, _, _, _, _, _) = OrtamKur();
        using var iptalKaynagi = new CancellationTokenSource();
        await iptalKaynagi.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            servis.GirisYapAsync("03 IPT 01", AracTipi.Otomobil, iptal: iptalKaynagi.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            servis.AktifBiletleriListeleAsync(iptal: iptalKaynagi.Token));
    }
}
