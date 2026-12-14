using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;

namespace Testler;

public class OdemeServisiTestleri
{
    private static (OdemeServisi Servis, SahteDepo<Odeme> Depo, SahteSaat Saat) OrtamKur()
    {
        var depo = new SahteDepo<Odeme>();
        var saat = new SahteSaat(new DateTimeOffset(2026, 12, 14, 14, 0, 0, TimeSpan.Zero));
        var servis = new OdemeServisi(depo, saat, NullLogger<OdemeServisi>.Instance);
        return (servis, depo, saat);
    }

    [Fact]
    public async Task Gecerli_odeme_makbuz_numarasi_ile_kaydedilir()
    {
        var (servis, depo, _) = OrtamKur();
        Guid biletId = Guid.NewGuid();

        Sonuc<Odeme> sonuc = await servis.OdemeAlAsync(biletId, "  03 abc 123 ", 95.5m, OdemeYontemi.KrediKarti);

        Odeme odeme = Assert.IsType<Basarili<Odeme>>(sonuc).Deger;
        Assert.Equal(biletId, odeme.BiletId);
        Assert.Equal("03 ABC 123", odeme.Plaka);
        Assert.Equal(95.5m, odeme.Tutar);
        Assert.Equal(OdemeYontemi.KrediKarti, odeme.Yontem);
        Assert.Equal(OdemeDurumu.Odendi, odeme.Durum);
        Assert.StartsWith("MKB-20261214-", odeme.MakbuzNo, StringComparison.Ordinal);

        IReadOnlyList<Odeme> kayitlar = await depo.OkuAsync();
        Assert.Single(kayitlar);
    }

    [Fact]
    public async Task Ayni_bilet_icin_ikinci_odeme_hatali_doner()
    {
        var (servis, _, _) = OrtamKur();
        Guid biletId = Guid.NewGuid();

        _ = await servis.OdemeAlAsync(biletId, "03 ABC 123", 50m, OdemeYontemi.Nakit);
        Sonuc<Odeme> ikinci = await servis.OdemeAlAsync(biletId, "03 ABC 123", 50m, OdemeYontemi.Nakit);

        Assert.IsType<Hatali<Odeme>>(ikinci);
    }

    [Fact]
    public async Task Gecersiz_odeme_argumanlari_istisna_firlatir()
    {
        var (servis, _, _) = OrtamKur();
        Guid biletId = Guid.NewGuid();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            servis.OdemeAlAsync(Guid.Empty, "03 ABC 123", 50m, OdemeYontemi.Nakit));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            servis.OdemeAlAsync(biletId, "   ", 50m, OdemeYontemi.Nakit));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.OdemeAlAsync(biletId, "03 ABC 123", -1m, OdemeYontemi.Nakit));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            servis.OdemeAlAsync(biletId, "03 ABC 123", 50m, (OdemeYontemi)99));
    }

    [Fact]
    public async Task Gecerli_makbuz_iade_edildiginde_durum_iade_edildi_olur()
    {
        var (servis, _, _) = OrtamKur();
        Odeme odeme = Assert.IsType<Basarili<Odeme>>(
            await servis.OdemeAlAsync(Guid.NewGuid(), "03 ABC 123", 100m, OdemeYontemi.KrediKarti)).Deger;

        Sonuc<Odeme> iadeSonucu = await servis.IadeYapAsync(odeme.MakbuzNo.ToLowerInvariant());

        Odeme iade = Assert.IsType<Basarili<Odeme>>(iadeSonucu).Deger;
        Assert.Equal(OdemeDurumu.IadeEdildi, iade.Durum);
    }

    [Fact]
    public async Task Bulunamayan_veya_zaten_iade_edilmis_makbuz_icin_iade_hatali_doner()
    {
        var (servis, _, _) = OrtamKur();

        Sonuc<Odeme> yok = await servis.IadeYapAsync("MKB-20261214-00000000");
        Assert.IsType<Hatali<Odeme>>(yok);

        Odeme odeme = Assert.IsType<Basarili<Odeme>>(
            await servis.OdemeAlAsync(Guid.NewGuid(), "03 ABC 123", 50m, OdemeYontemi.Nakit)).Deger;
        _ = await servis.IadeYapAsync(odeme.MakbuzNo);

        Sonuc<Odeme> ikinciIade = await servis.IadeYapAsync(odeme.MakbuzNo);
        Assert.IsType<Hatali<Odeme>>(ikinciIade);
    }

    [Fact]
    public async Task Odeme_yontemine_gore_ozet_iadeleri_ve_farkli_gunleri_haric_tutar()
    {
        var (servis, _, saat) = OrtamKur();

        _ = await servis.OdemeAlAsync(Guid.NewGuid(), "03 A 01", 50m, OdemeYontemi.Nakit);
        _ = await servis.OdemeAlAsync(Guid.NewGuid(), "03 A 02", 120m, OdemeYontemi.KrediKarti);
        _ = await servis.OdemeAlAsync(Guid.NewGuid(), "03 A 03", 80m, OdemeYontemi.KrediKarti);

        Odeme iadeEdilecek = Assert.IsType<Basarili<Odeme>>(
            await servis.OdemeAlAsync(Guid.NewGuid(), "03 A 04", 200m, OdemeYontemi.HgsOgs)).Deger;
        _ = await servis.IadeYapAsync(iadeEdilecek.MakbuzNo);

        saat.Ilerlet(TimeSpan.FromDays(1));
        _ = await servis.OdemeAlAsync(Guid.NewGuid(), "03 A 05", 500m, OdemeYontemi.Nakit);

        IReadOnlyList<OdemeYontemiOzeti> ozet =
            await servis.OdemeYontemineGoreOzetGetirAsync(new DateOnly(2026, 12, 14));

        Assert.Equal(2, ozet.Count);
        Assert.Equal(OdemeYontemi.KrediKarti, ozet[0].Yontem);
        Assert.Equal(2, ozet[0].IslemAdedi);
        Assert.Equal(200m, ozet[0].ToplamTutar);
        Assert.Equal(OdemeYontemi.Nakit, ozet[1].Yontem);
        Assert.Equal(1, ozet[1].IslemAdedi);
        Assert.Equal(50m, ozet[1].ToplamTutar);
    }
}
