using System.Globalization;
using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Testler;

public class DenetimServisiTestleri
{
    private static readonly TimeSpan TestZamanAsimi = TimeSpan.FromSeconds(5);

    private static (DenetimKanali Kanal, DenetimServisi Servis, SahteDepo<DenetimKaydi> Depo, SahteSaat Saat)
        OrtamKur(int kapasite = 32)
    {
        var saat = new SahteSaat(new DateTimeOffset(2026, 12, 27, 15, 0, 0, TimeSpan.Zero));
        var kanal = new DenetimKanali(saat, kapasite);
        var depo = new SahteDepo<DenetimKaydi>();
        var servis = new DenetimServisi(kanal, depo, NullLogger<DenetimServisi>.Instance);
        return (kanal, servis, depo, saat);
    }

    [Fact]
    public async Task Kanala_yazilan_kayitlar_tuketici_tarafindan_depoya_islenir()
    {
        var (kanal, servis, depo, _) = OrtamKur();

        Task tuketiciGorevi = servis.KuyruguIsleAsync();

        await kanal.KaydetAsync(DenetimOlayTipi.AracGirisi, "sube-01", "  03 abc 123 ", "Araç giriş yaptı.");
        await kanal.KaydetAsync(DenetimOlayTipi.KapasiteUyarisi, "SUBE-01", null, "Doluluk %90 eşiğini aştı.");
        kanal.Tamamla();

        await tuketiciGorevi.WaitAsync(TestZamanAsimi);

        IReadOnlyList<DenetimKaydi> kayitlar = await depo.OkuAsync();
        Assert.Equal(2, kayitlar.Count);
        Assert.Equal("SUBE-01", kayitlar[0].SubeKodu);
        Assert.Equal("03 ABC 123", kayitlar[0].Plaka);
        Assert.Null(kayitlar[1].Plaka);
    }

    [Fact]
    public async Task Dar_kapasiteli_kanalda_eszamanli_ureticiler_veri_kaybi_olmadan_islenir()
    {
        var (kanal, servis, depo, _) = OrtamKur(kapasite: 4);
        Task tuketiciGorevi = servis.KuyruguIsleAsync();

        Task[] ureticiler = Enumerable.Range(1, 20)
            .Select(i => kanal.KaydetAsync(
                DenetimOlayTipi.AracGirisi,
                "SUBE-01",
                string.Create(CultureInfo.InvariantCulture, $"03 T {i:D2}"),
                "Eşzamanlı giriş").AsTask())
            .ToArray();

        await Task.WhenAll(ureticiler).WaitAsync(TestZamanAsimi);
        kanal.Tamamla();
        await tuketiciGorevi.WaitAsync(TestZamanAsimi);

        IReadOnlyList<DenetimKaydi> kayitlar = await depo.OkuAsync();
        Assert.Equal(20, kayitlar.Count);
    }

    [Fact]
    public async Task Kapatilmis_kanala_yazmak_invalid_operation_exception_firlatir()
    {
        var (kanal, _, _, _) = OrtamKur();
        kanal.Tamamla();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            kanal.KaydetAsync(DenetimOlayTipi.AracGirisi, "SUBE-01", "03 ABC 01", "Geç kayıt").AsTask());
    }

    [Fact]
    public async Task Gecersiz_argumanlar_koruma_cumleleriyle_istisna_firlatir()
    {
        var saat = new SahteSaat(DateTimeOffset.UtcNow);
        Assert.Throws<ArgumentOutOfRangeException>(() => new DenetimKanali(saat, kapasite: 0));

        var (kanal, servis, _, _) = OrtamKur();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            kanal.KaydetAsync((DenetimOlayTipi)99, "SUBE-01", null, "Test").AsTask());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            kanal.KaydetAsync(DenetimOlayTipi.AracGirisi, "   ", null, "Test").AsTask());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            kanal.KaydetAsync(DenetimOlayTipi.AracGirisi, "SUBE-01", null, "").AsTask());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.SonKayitlariGetirAsync(adet: 0));
    }

    [Fact]
    public async Task Son_kayitlar_ters_kronolojik_siralanir_ve_olay_tipine_gore_gruplanir()
    {
        var (kanal, servis, _, saat) = OrtamKur();
        Task tuketiciGorevi = servis.KuyruguIsleAsync();

        await kanal.KaydetAsync(DenetimOlayTipi.AracGirisi, "SUBE-01", "03 A 01", "1. giriş");
        saat.Ilerlet(TimeSpan.FromMinutes(5));
        await kanal.KaydetAsync(DenetimOlayTipi.AracGirisi, "SUBE-01", "03 A 02", "2. giriş");
        saat.Ilerlet(TimeSpan.FromMinutes(5));
        await kanal.KaydetAsync(DenetimOlayTipi.OdemeAlindi, "SUBE-01", "03 A 01", "Ödeme alındı");
        kanal.Tamamla();

        await tuketiciGorevi.WaitAsync(TestZamanAsimi);

        IReadOnlyList<DenetimKaydi> sonIki = await servis.SonKayitlariGetirAsync(adet: 2);
        Assert.Equal(2, sonIki.Count);
        Assert.Equal(DenetimOlayTipi.OdemeAlindi, sonIki[0].OlayTipi);
        Assert.Equal("03 A 02", sonIki[1].Plaka);

        IReadOnlyList<DenetimOlayOzeti> ozet = await servis.OlayTipineGoreOzetGetirAsync();
        Assert.Equal(2, ozet.Count);
        Assert.Equal(DenetimOlayTipi.AracGirisi, ozet[0].OlayTipi);
        Assert.Equal(2, ozet[0].KayitAdedi);
    }

    [Fact]
    public async Task Operasyonel_servisler_tum_kritik_olaylari_denetim_kanalina_iletir()
    {
        var (kanal, denetimServisi, denetimDeposu, saat) = OrtamKur();
        Task tuketiciGorevi = denetimServisi.KuyruguIsleAsync();

        var ayarlar = Options.Create(new OtoparkAyarlari
        {
            AbonelikAktif = true,
            DolulukUyariYuzdesi = 90,
            SaatlikUcret = 50m,
        });

        var yerDeposu = new SahteDepo<ParkYeri>(
        [
            new(Guid.NewGuid(), "SUBE-01", "Zemin Kat", "A-01", ParkYeriTipi.Standart, false),
        ]);
        var biletDeposu = new SahteDepo<Bilet>();
        var odemeDeposu = new SahteDepo<Odeme>();
        var abonelikDeposu = new SahteDepo<Abonelik>();

        var ucretlendirme = new UcretlendirmeServisi(ayarlar);
        var odemeServisi = new OdemeServisi(odemeDeposu, saat, NullLogger<OdemeServisi>.Instance, kanal);
        var abonelikServisi = new AbonelikServisi(abonelikDeposu, ayarlar, saat, NullLogger<AbonelikServisi>.Instance, kanal);
        using var biletServisi = new BiletServisi(
            biletDeposu,
            yerDeposu,
            ucretlendirme,
            odemeServisi,
            abonelikServisi,
            ayarlar,
            saat,
            NullLogger<BiletServisi>.Instance,
            kanal);

        _ = await abonelikServisi.AbonelikOlusturAsync("03 DEN 01", "Uğur", AbonelikPlani.Aylik);
        _ = await biletServisi.GirisYapAsync("03 DEN 01", AracTipi.Otomobil); // 1/1 -> %100 -> KapasiteUyarisi da üretir
        saat.Ilerlet(TimeSpan.FromMinutes(45));
        CikisMakbuzu makbuz = Assert.IsType<Basarili<CikisMakbuzu>>(
            await biletServisi.CikisYapAsync("03 DEN 01", OdemeYontemi.KrediKarti)).Deger;
        _ = await odemeServisi.IadeYapAsync(makbuz.Odeme.MakbuzNo);
        _ = await abonelikServisi.AbonelikIptalEtAsync("03 DEN 01");

        kanal.Tamamla();
        await tuketiciGorevi.WaitAsync(TestZamanAsimi);

        IReadOnlyList<DenetimKaydi> kayitlar = await denetimDeposu.OkuAsync();
        Assert.Equal(7, kayitlar.Count);
        Assert.Contains(kayitlar, k => k.OlayTipi == DenetimOlayTipi.AbonelikOlusturuldu);
        Assert.Contains(kayitlar, k => k.OlayTipi == DenetimOlayTipi.AracGirisi);
        Assert.Contains(kayitlar, k => k.OlayTipi == DenetimOlayTipi.KapasiteUyarisi);
        Assert.Contains(kayitlar, k => k.OlayTipi == DenetimOlayTipi.OdemeAlindi);
        Assert.Contains(kayitlar, k => k.OlayTipi == DenetimOlayTipi.AracCikisi);
        Assert.Contains(kayitlar, k => k.OlayTipi == DenetimOlayTipi.OdemeIadesi);
        Assert.Contains(kayitlar, k => k.OlayTipi == DenetimOlayTipi.AbonelikIptalEdildi);
    }

    [Fact]
    public async Task Hazir_bekleyen_on_bes_kayit_toplu_okumayla_tek_seferde_diske_yazilir()
    {
        var (kanal, servis, depo, _) = OrtamKur(kapasite: 32);

        for (int i = 1; i <= 15; i++)
        {
            await kanal.KaydetAsync(
                DenetimOlayTipi.AracGirisi,
                "SUBE-01",
                string.Create(CultureInfo.InvariantCulture, $"03 B {i:D2}"),
                "Toplu yazım testi");
        }

        kanal.Tamamla();
        await servis.KuyruguIsleAsync().WaitAsync(TestZamanAsimi);

        IReadOnlyList<DenetimKaydi> kayitlar = await depo.OkuAsync();
        Assert.Equal(15, kayitlar.Count);
        Assert.Equal(1, depo.YazmaSayisi);
    }

    [Fact]
    public async Task Tekil_okuyucu_ve_gecersiz_toplu_adet_siniri_dogru_calisir()
    {
        var (kanal, _, _, _) = OrtamKur();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
        {
            await foreach (IReadOnlyList<DenetimKaydi> _ in kanal.TopluOkuyucuAsync(azamiTopluAdet: 0))
            {
            }
        });

        await kanal.KaydetAsync(DenetimOlayTipi.AracGirisi, "SUBE-01", "03 TK 01", "Tekil okuma");
        kanal.Tamamla();

        List<DenetimKaydi> okunanlar = [];
        await foreach (DenetimKaydi k in kanal.OkuyucuAsync())
        {
            okunanlar.Add(k);
        }

        Assert.Single(okunanlar);
        Assert.Equal("03 TK 01", okunanlar[0].Plaka);
    }
}
