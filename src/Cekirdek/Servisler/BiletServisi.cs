using System.Globalization;
using Cekirdek.Modeller;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cekirdek.Servisler;

/// <summary>
/// Araç giriş (Check-In), çıkış (Check-Out), anlık tahmini ücret sorgulama, aktif bilet listeleme,
/// günlük ciro raporu ve kapasite eşiği olaylarını eşzamanlılık güvenliğiyle yöneten çekirdek servis.
/// </summary>
public sealed class BiletServisi(
    IDepo<Bilet> biletDeposu,
    IDepo<ParkYeri> parkYeriDeposu,
    UcretlendirmeServisi ucretlendirme,
    OdemeServisi odemeServisi,
    AbonelikServisi abonelikServisi,
    IOptions<OtoparkAyarlari> ayarSecenekleri,
    TimeProvider saat,
    ILogger<BiletServisi> gunluk,
    IDenetimKuyrugu? denetimKuyrugu = null) : IDisposable
{
    private readonly IDepo<Bilet> _biletDeposu = biletDeposu ?? throw new ArgumentNullException(nameof(biletDeposu));
    private readonly IDepo<ParkYeri> _parkYeriDeposu = parkYeriDeposu ?? throw new ArgumentNullException(nameof(parkYeriDeposu));
    private readonly UcretlendirmeServisi _ucretlendirme = ucretlendirme ?? throw new ArgumentNullException(nameof(ucretlendirme));
    private readonly OdemeServisi _odemeServisi = odemeServisi ?? throw new ArgumentNullException(nameof(odemeServisi));
    private readonly AbonelikServisi _abonelikServisi = abonelikServisi ?? throw new ArgumentNullException(nameof(abonelikServisi));
    private readonly OtoparkAyarlari _ayarlar = (ayarSecenekleri ?? throw new ArgumentNullException(nameof(ayarSecenekleri))).Value;
    private readonly TimeProvider _saat = saat ?? throw new ArgumentNullException(nameof(saat));
    private readonly ILogger<BiletServisi> _gunluk = gunluk ?? throw new ArgumentNullException(nameof(gunluk));
    private readonly IDenetimKuyrugu? _denetimKuyrugu = denetimKuyrugu;
    private readonly SemaphoreSlim _islemKilidi = new(1, 1);

    public event EventHandler<KapasiteDolduOlayi>? KapasiteDoldu;

    public async Task<Sonuc<Bilet>> GirisYapAsync(
        string plaka,
        AracTipi aracTipi,
        string? subeKodu = null,
        CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);

        if (!Enum.IsDefined(aracTipi))
            throw new ArgumentOutOfRangeException(nameof(aracTipi), aracTipi, "Geçersiz araç tipi.");

        string duzenliPlaka = PlakaYardimcisi.Duzenle(plaka);
        string hedeflenenSube = _ayarlar.SubeKoduCozumle(subeKodu);

        if (!_ayarlar.SubeKullanilabilirMi(hedeflenenSube))
            return new Hatali<Bilet>(OtoparkAyarlari.CokluSubeKapaliMesaji);

        await _islemKilidi.WaitAsync(iptal);
        try
        {
            IReadOnlyList<Bilet> biletler = await _biletDeposu.OkuAsync(iptal);

            bool zatenIceride = biletler.Any(b =>
                b.AktifMi && b.Plaka.Equals(duzenliPlaka, StringComparison.OrdinalIgnoreCase));

            if (zatenIceride)
                return new Hatali<Bilet>($"'{duzenliPlaka}' plakalı araç zaten otoparkta bulunuyor.");

            IReadOnlyList<ParkYeri> parkYerleri = await _parkYeriDeposu.OkuAsync(iptal);
            ParkYeri? uygunYer = ParkYeriServisi.UygunBosYerSec(parkYerleri, hedeflenenSube, aracTipi);

            if (uygunYer is null)
                return new Hatali<Bilet>($"'{hedeflenenSube}' şubesinde '{aracTipi}' için uygun boş park yeri yok.");

            ParkYeri doluYer = uygunYer with { DoluMu = true };
            List<ParkYeri> guncelYerler =
            [
                .. parkYerleri.Select(y => y.Id == uygunYer.Id ? doluYer : y),
            ];

            var yeniBilet = new Bilet(
                Id: Guid.NewGuid(),
                Plaka: duzenliPlaka,
                AracTipi: aracTipi,
                ParkYeriId: uygunYer.Id,
                SubeKodu: hedeflenenSube,
                GirisZamani: _saat.GetUtcNow(),
                CikisZamani: null,
                HesaplananUcret: 0m,
                AktifMi: true);

            List<Bilet> guncelBiletler = [.. biletler, yeniBilet];

            await _parkYeriDeposu.YazAsync(guncelYerler, iptal);
            await _biletDeposu.YazAsync(guncelBiletler, iptal);

            _gunluk.LogInformation("Araç girişi yapıldı: {Plaka} ({AracTipi}) -> {Sube}/{Yer}",
                yeniBilet.Plaka, yeniBilet.AracTipi, hedeflenenSube, uygunYer.YerNumarasi);

            if (_denetimKuyrugu is not null)
            {
                await _denetimKuyrugu.KaydetAsync(
                    DenetimOlayTipi.AracGirisi,
                    hedeflenenSube,
                    yeniBilet.Plaka,
                    $"Giriş: {uygunYer.BolgeAdi}/{uygunYer.YerNumarasi} ({aracTipi})",
                    iptal);
            }

            await KapasiteEsiginiDenetleAsync(hedeflenenSube, guncelYerler, iptal);

            return new Basarili<Bilet>(yeniBilet);
        }
        finally
        {
            _islemKilidi.Release();
        }
    }

    public async Task<Sonuc<CikisMakbuzu>> CikisYapAsync(
        string plaka,
        OdemeYontemi odemeYontemi = OdemeYontemi.Nakit,
        bool kayipBiletMi = false,
        CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);

        if (!Enum.IsDefined(odemeYontemi))
            throw new ArgumentOutOfRangeException(nameof(odemeYontemi), odemeYontemi, "Geçersiz ödeme yöntemi.");

        string duzenliPlaka = PlakaYardimcisi.Duzenle(plaka);

        await _islemKilidi.WaitAsync(iptal);
        try
        {
            IReadOnlyList<Bilet> biletler = await _biletDeposu.OkuAsync(iptal);

            Bilet? aktifBilet = biletler.FirstOrDefault(b =>
                b.AktifMi && b.Plaka.Equals(duzenliPlaka, StringComparison.OrdinalIgnoreCase));

            if (aktifBilet is null)
                return new Hatali<CikisMakbuzu>($"'{duzenliPlaka}' plakası için aktif park bileti bulunamadı.");

            Abonelik? aktifAbonelik = await _abonelikServisi.AktifAbonelikBulAsync(aktifBilet.Plaka, iptal);
            if (odemeYontemi == OdemeYontemi.Abonelik && aktifAbonelik is null)
            {
                return new Hatali<CikisMakbuzu>(
                    $"'{duzenliPlaka}' plakası için geçerli aktif abonelik bulunmadığından abonelik ödeme yöntemi kullanılamaz.");
            }

            decimal indirimOrani = aktifAbonelik?.IndirimOrani ?? 0m;
            DateTimeOffset cikisZamani = _saat.GetUtcNow();
            decimal ucret = _ucretlendirme.Hesapla(
                aktifBilet.GirisZamani,
                cikisZamani,
                aktifBilet.AracTipi,
                kayipBiletMi,
                indirimOrani);

            Sonuc<Odeme> odemeSonucu = await _odemeServisi.OdemeAlAsync(
                aktifBilet.Id,
                aktifBilet.Plaka,
                ucret,
                odemeYontemi,
                iptal);

            if (odemeSonucu is Hatali<Odeme>(var odemeHatasi))
                return new Hatali<CikisMakbuzu>(odemeHatasi);

            Odeme odeme = ((Basarili<Odeme>)odemeSonucu).Deger;

            Bilet kapananBilet = aktifBilet with
            {
                CikisZamani = cikisZamani,
                HesaplananUcret = ucret,
                AktifMi = false,
                KayipBiletMi = kayipBiletMi,
            };

            IReadOnlyList<ParkYeri> parkYerleri = await _parkYeriDeposu.OkuAsync(iptal);
            List<ParkYeri> guncelYerler =
            [
                .. parkYerleri.Select(y => y.Id == aktifBilet.ParkYeriId ? y with { DoluMu = false } : y),
            ];

            List<Bilet> guncelBiletler =
            [
                .. biletler.Select(b => b.Id == aktifBilet.Id ? kapananBilet : b),
            ];

            await _biletDeposu.YazAsync(guncelBiletler, iptal);
            await _parkYeriDeposu.YazAsync(guncelYerler, iptal);

            _gunluk.LogInformation("Araç çıkışı yapıldı: {Plaka} | Ücret: {Ucret:F2} TL | İndirim: %{Indirim:F0} | Makbuz: {MakbuzNo} | Kayıp Bilet: {Kayip}",
                kapananBilet.Plaka, kapananBilet.HesaplananUcret, indirimOrani * 100m, odeme.MakbuzNo, kayipBiletMi);

            if (_denetimKuyrugu is not null)
            {
                await _denetimKuyrugu.KaydetAsync(
                    DenetimOlayTipi.AracCikisi,
                    kapananBilet.SubeKodu,
                    kapananBilet.Plaka,
                    string.Create(CultureInfo.InvariantCulture, $"Çıkış: {kapananBilet.HesaplananUcret:F2} TL | Makbuz: {odeme.MakbuzNo}") +
                    (kayipBiletMi ? " [KAYIP BİLET]" : string.Empty),
                    iptal);
            }

            return new Basarili<CikisMakbuzu>(new CikisMakbuzu(kapananBilet, odeme, indirimOrani));
        }
        finally
        {
            _islemKilidi.Release();
        }
    }

    public async Task<Sonuc<AnlikUcretOzeti>> AnlikUcretSorgulaAsync(
        string plaka,
        CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);

        string duzenliPlaka = PlakaYardimcisi.Duzenle(plaka);
        IReadOnlyList<Bilet> biletler = await _biletDeposu.OkuAsync(iptal);

        Bilet? aktifBilet = biletler.FirstOrDefault(b =>
            b.AktifMi && b.Plaka.Equals(duzenliPlaka, StringComparison.OrdinalIgnoreCase));

        if (aktifBilet is null)
            return new Hatali<AnlikUcretOzeti>($"'{duzenliPlaka}' plakası için aktif park bileti bulunamadı.");

        DateTimeOffset sorguZamani = _saat.GetUtcNow();
        Abonelik? aktifAbonelik = await _abonelikServisi.AktifAbonelikBulAsync(aktifBilet.Plaka, iptal);
        decimal indirimOrani = aktifAbonelik?.IndirimOrani ?? 0m;

        DateTimeOffset gecerliSorguZamani = sorguZamani < aktifBilet.GirisZamani
            ? aktifBilet.GirisZamani
            : sorguZamani;

        double gecenDakika = Math.Round((gecerliSorguZamani - aktifBilet.GirisZamani).TotalMinutes, 1);
        decimal tahminiUcret = _ucretlendirme.Hesapla(
            aktifBilet.GirisZamani,
            gecerliSorguZamani,
            aktifBilet.AracTipi,
            kayipBiletMi: false,
            abonelikIndirimOrani: indirimOrani);

        return new Basarili<AnlikUcretOzeti>(new AnlikUcretOzeti(
            Plaka: aktifBilet.Plaka,
            AracTipi: aktifBilet.AracTipi,
            SubeKodu: aktifBilet.SubeKodu,
            GirisZamani: aktifBilet.GirisZamani,
            SorguZamani: gecerliSorguZamani,
            GecenDakika: gecenDakika,
            TahminiUcret: tahminiUcret,
            AktifAbonelikPlani: aktifAbonelik?.Plan,
            AbonelikIndirimOrani: indirimOrani));
    }

    public async Task<IReadOnlyList<Bilet>> AktifBiletleriListeleAsync(
        string? subeKodu = null,
        CancellationToken iptal = default)
    {
        IReadOnlyList<Bilet> biletler = await _biletDeposu.OkuAsync(iptal);

        IEnumerable<Bilet> sorgu = biletler.Where(b => b.AktifMi);
        if (!string.IsNullOrWhiteSpace(subeKodu))
        {
            string aranan = subeKodu.Trim();
            sorgu = sorgu.Where(b => b.SubeKodu.Equals(aranan, StringComparison.OrdinalIgnoreCase));
        }

        return [.. sorgu.OrderBy(b => b.GirisZamani)];
    }

    public async Task<GunlukCiroOzeti> GunlukCiroRaporuGetirAsync(
        DateOnly tarih,
        CancellationToken iptal = default)
    {
        IReadOnlyList<Bilet> biletler = await _biletDeposu.OkuAsync(iptal);

        List<Bilet> gununBiletleri =
        [
            .. biletler.Where(b =>
                !b.AktifMi &&
                b.CikisZamani is { } cikis &&
                DateOnly.FromDateTime(cikis.UtcDateTime) == tarih),
        ];

        decimal toplamCiro = gununBiletleri.Sum(b => b.HesaplananUcret);
        double ortalamaDakika = gununBiletleri.Count == 0
            ? 0d
            : Math.Round(gununBiletleri.Average(b => (b.CikisZamani!.Value - b.GirisZamani).TotalMinutes), 1);

        List<AracTipiCiroDetayi> dagilim =
        [
            .. gununBiletleri
                .GroupBy(b => b.AracTipi)
                .OrderByDescending(g => g.Sum(x => x.HesaplananUcret))
                .Select(g => new AracTipiCiroDetayi(
                    AracTipi: g.Key,
                    IslemAdedi: g.Count(),
                    ToplamCiro: g.Sum(x => x.HesaplananUcret))),
        ];

        return new GunlukCiroOzeti(tarih, gununBiletleri.Count, toplamCiro, ortalamaDakika, dagilim);
    }

    public void Dispose() => _islemKilidi.Dispose();

    private async Task KapasiteEsiginiDenetleAsync(
        string subeKodu,
        IReadOnlyList<ParkYeri> yerler,
        CancellationToken iptal)
    {
        List<ParkYeri> subeYerleri =
        [
            .. yerler.Where(y => y.SubeKodu.Equals(subeKodu, StringComparison.OrdinalIgnoreCase)),
        ];

        if (subeYerleri.Count == 0)
            return;

        int dolu = subeYerleri.Count(y => y.DoluMu);
        double oran = Math.Round((double)dolu / subeYerleri.Count * 100d, 1);

        if (oran >= _ayarlar.DolulukUyariYuzdesi)
        {
            var olay = new KapasiteDolduOlayi(
                SubeKodu: subeKodu,
                ToplamYer: subeYerleri.Count,
                DoluYer: dolu,
                DolulukOrani: oran,
                EsikYuzdesi: _ayarlar.DolulukUyariYuzdesi);

            _gunluk.LogWarning("Kapasite eşiği aşıldı: {Sube} %{Oran:F1} ({Dolu}/{Toplam})",
                olay.SubeKodu, olay.DolulukOrani, olay.DoluYer, olay.ToplamYer);

            KapasiteDoldu?.Invoke(this, olay);

            if (_denetimKuyrugu is not null)
            {
                await _denetimKuyrugu.KaydetAsync(
                    DenetimOlayTipi.KapasiteUyarisi,
                    subeKodu,
                    null,
                    string.Create(CultureInfo.InvariantCulture, $"Doluluk %{olay.DolulukOrani:F1} ({olay.DoluYer}/{olay.ToplamYer})"),
                    iptal);
            }
        }
    }
}
