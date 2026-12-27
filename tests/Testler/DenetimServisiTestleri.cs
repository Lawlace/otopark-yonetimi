using System.Globalization;
using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging.Abstractions;

namespace Testler;

public class DenetimServisiTestleri
{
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

        await tuketiciGorevi;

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

        await Task.WhenAll(ureticiler);
        kanal.Tamamla();
        await tuketiciGorevi;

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

        await tuketiciGorevi;

        IReadOnlyList<DenetimKaydi> sonIki = await servis.SonKayitlariGetirAsync(adet: 2);
        Assert.Equal(2, sonIki.Count);
        Assert.Equal(DenetimOlayTipi.OdemeAlindi, sonIki[0].OlayTipi);
        Assert.Equal("03 A 02", sonIki[1].Plaka);

        IReadOnlyList<DenetimOlayOzeti> ozet = await servis.OlayTipineGoreOzetGetirAsync();
        Assert.Equal(2, ozet.Count);
        Assert.Equal(DenetimOlayTipi.AracGirisi, ozet[0].OlayTipi);
        Assert.Equal(2, ozet[0].KayitAdedi);
    }
}
