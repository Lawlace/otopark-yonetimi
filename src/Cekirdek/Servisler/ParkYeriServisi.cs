using Cekirdek.Modeller;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cekirdek.Servisler;

/// <summary>
/// Şube -> Bölge -> Park Yeri hiyerarşisini, araç tipine uygun yer eşleştirmesini
/// ve anlık doluluk özetlerini yöneten çekirdek servis.
/// </summary>
public sealed class ParkYeriServisi(
    IDepo<ParkYeri> depo,
    IOptions<OtoparkAyarlari> ayarSecenekleri,
    ILogger<ParkYeriServisi> gunluk)
{
    private readonly IDepo<ParkYeri> _depo = depo ?? throw new ArgumentNullException(nameof(depo));
    private readonly OtoparkAyarlari _ayarlar = (ayarSecenekleri ?? throw new ArgumentNullException(nameof(ayarSecenekleri))).Value;
    private readonly ILogger<ParkYeriServisi> _gunluk = gunluk ?? throw new ArgumentNullException(nameof(gunluk));

    public async Task<Sonuc<ParkYeri>> ParkYeriEkleAsync(
        string yerNumarasi,
        ParkYeriTipi tip,
        string? subeKodu = null,
        string? bolgeAdi = null,
        CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(yerNumarasi);

        if (!Enum.IsDefined(tip))
            throw new ArgumentOutOfRangeException(nameof(tip), tip, "Geçersiz park yeri tipi.");

        string hedeflenenSube = string.IsNullOrWhiteSpace(subeKodu)
            ? _ayarlar.VarsayilanSubeKodu
            : subeKodu.Trim().ToUpperInvariant();

        if (!_ayarlar.CokluSubeAktif &&
            !hedeflenenSube.Equals(_ayarlar.VarsayilanSubeKodu, StringComparison.OrdinalIgnoreCase))
        {
            return new Hatali<ParkYeri>("Çoklu şube yönetimi devre dışı (Otopark:CokluSubeAktif = false).");
        }

        string hedeflenenBolge = string.IsNullOrWhiteSpace(bolgeAdi)
            ? _ayarlar.VarsayilanBolgeAdi
            : bolgeAdi.Trim();

        string duzenliNumara = yerNumarasi.Trim().ToUpperInvariant();

        IReadOnlyList<ParkYeri> mevcutlar = await _depo.OkuAsync(iptal);

        bool zatenVar = mevcutlar.Any(y =>
            y.SubeKodu.Equals(hedeflenenSube, StringComparison.OrdinalIgnoreCase) &&
            y.BolgeAdi.Equals(hedeflenenBolge, StringComparison.OrdinalIgnoreCase) &&
            y.YerNumarasi.Equals(duzenliNumara, StringComparison.OrdinalIgnoreCase));

        if (zatenVar)
            return new Hatali<ParkYeri>($"'{hedeflenenSube} / {hedeflenenBolge} / {duzenliNumara}' park yeri zaten kayıtlı.");

        var yeniYer = new ParkYeri(
            Id: Guid.NewGuid(),
            SubeKodu: hedeflenenSube,
            BolgeAdi: hedeflenenBolge,
            YerNumarasi: duzenliNumara,
            Tip: tip,
            DoluMu: false);

        List<ParkYeri> guncelListe = [.. mevcutlar, yeniYer];
        await _depo.YazAsync(guncelListe, iptal);

        _gunluk.LogInformation("Park yeri eklendi: {Sube}/{Bolge}/{Numara} ({Tip})",
            yeniYer.SubeKodu, yeniYer.BolgeAdi, yeniYer.YerNumarasi, yeniYer.Tip);

        return new Basarili<ParkYeri>(yeniYer);
    }

    public async Task<Sonuc<int>> VarsayilanOtoparkiHazirlaAsync(CancellationToken iptal = default)
    {
        IReadOnlyList<ParkYeri> mevcutlar = await _depo.OkuAsync(iptal);
        if (mevcutlar.Count > 0)
            return new Hatali<int>("Otoparkta zaten tanımlı park yerleri bulunuyor.");

        string sube = _ayarlar.VarsayilanSubeKodu;
        string bolge = _ayarlar.VarsayilanBolgeAdi;

        List<ParkYeri> baslangicYerleri =
        [
            new(Guid.NewGuid(), sube, bolge, "A-01", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), sube, bolge, "A-02", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), sube, bolge, "A-03", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), sube, bolge, "A-04", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), sube, bolge, "A-05", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), sube, bolge, "A-06", ParkYeriTipi.Standart, false),
            new(Guid.NewGuid(), sube, bolge, "E-01", ParkYeriTipi.Engelli, false),
            new(Guid.NewGuid(), sube, bolge, "EV-01", ParkYeriTipi.Elektrikli, false),
            new(Guid.NewGuid(), sube, bolge, "EV-02", ParkYeriTipi.Elektrikli, false),
            new(Guid.NewGuid(), sube, bolge, "V-01", ParkYeriTipi.Vip, false),
        ];

        await _depo.YazAsync(baslangicYerleri, iptal);

        _gunluk.LogInformation("Varsayılan otopark ({Sube} / {Bolge}) {Adet} park yeri ile hazırlandı.",
            sube, bolge, baslangicYerleri.Count);

        return new Basarili<int>(baslangicYerleri.Count);
    }

    public async Task<Sonuc<ParkYeri>> UygunYerBulAsync(
        AracTipi aracTipi,
        string? subeKodu = null,
        CancellationToken iptal = default)
    {
        if (!Enum.IsDefined(aracTipi))
            throw new ArgumentOutOfRangeException(nameof(aracTipi), aracTipi, "Geçersiz araç tipi.");

        string hedeflenenSube = string.IsNullOrWhiteSpace(subeKodu)
            ? _ayarlar.VarsayilanSubeKodu
            : subeKodu.Trim().ToUpperInvariant();

        if (!_ayarlar.CokluSubeAktif &&
            !hedeflenenSube.Equals(_ayarlar.VarsayilanSubeKodu, StringComparison.OrdinalIgnoreCase))
        {
            return new Hatali<ParkYeri>("Çoklu şube yönetimi devre dışı (Otopark:CokluSubeAktif = false).");
        }

        IReadOnlyList<ParkYeri> mevcutlar = await _depo.OkuAsync(iptal);

        ParkYeri? uygun = mevcutlar
            .Where(y => !y.DoluMu && y.SubeKodu.Equals(hedeflenenSube, StringComparison.OrdinalIgnoreCase))
            .Where(y => AracYerUyumluMu(aracTipi, y.Tip))
            .OrderBy(y => UyumOnceligi(aracTipi, y.Tip))
            .ThenBy(y => y.YerNumarasi, StringComparer.Ordinal)
            .FirstOrDefault();

        if (uygun is null)
            return new Hatali<ParkYeri>($"'{hedeflenenSube}' şubesinde '{aracTipi}' için uygun boş park yeri bulunamadı.");

        return new Basarili<ParkYeri>(uygun);
    }

    public async Task<DolulukOzeti> DolulukDurumuGetirAsync(
        string? subeKodu = null,
        CancellationToken iptal = default)
    {
        string hedeflenenSube = string.IsNullOrWhiteSpace(subeKodu)
            ? _ayarlar.VarsayilanSubeKodu
            : subeKodu.Trim().ToUpperInvariant();

        IReadOnlyList<ParkYeri> mevcutlar = await _depo.OkuAsync(iptal);

        List<ParkYeri> subeYerleri = [.. mevcutlar.Where(y =>
            y.SubeKodu.Equals(hedeflenenSube, StringComparison.OrdinalIgnoreCase))];

        int toplam = subeYerleri.Count;
        int dolu = subeYerleri.Count(y => y.DoluMu);
        int bos = toplam - dolu;
        double oran = toplam == 0 ? 0d : Math.Round((double)dolu / toplam * 100d, 1);

        List<TipDolulukDetayi> dagilim =
        [
            .. subeYerleri
                .GroupBy(y => y.Tip)
                .OrderBy(g => g.Key)
                .Select(g => new TipDolulukDetayi(
                    Tip: g.Key,
                    Toplam: g.Count(),
                    Dolu: g.Count(x => x.DoluMu),
                    Bos: g.Count(x => !x.DoluMu))),
        ];

        return new DolulukOzeti(hedeflenenSube, toplam, dolu, bos, oran, dagilim);
    }

    public async Task<IReadOnlyList<ParkYeri>> TumYerleriListeleAsync(
        string? subeKodu = null,
        CancellationToken iptal = default)
    {
        IReadOnlyList<ParkYeri> mevcutlar = await _depo.OkuAsync(iptal);

        IEnumerable<ParkYeri> sorgu = mevcutlar;
        if (!string.IsNullOrWhiteSpace(subeKodu))
        {
            string arananSube = subeKodu.Trim();
            sorgu = sorgu.Where(y => y.SubeKodu.Equals(arananSube, StringComparison.OrdinalIgnoreCase));
        }

        return
        [
            .. sorgu
                .OrderBy(y => y.SubeKodu, StringComparer.Ordinal)
                .ThenBy(y => y.BolgeAdi, StringComparer.Ordinal)
                .ThenBy(y => y.YerNumarasi, StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// Desen eşleme (switch ifadesi) ile araç tipi ve park yeri tipi uyumluluğunu denetler.
    /// </summary>
    public static bool AracYerUyumluMu(AracTipi aracTipi, ParkYeriTipi yerTipi) => (aracTipi, yerTipi) switch
    {
        (AracTipi.Engelli, ParkYeriTipi.Engelli or ParkYeriTipi.Standart) => true,
        (AracTipi.Elektrikli, ParkYeriTipi.Elektrikli or ParkYeriTipi.Standart) => true,
        (AracTipi.Otomobil or AracTipi.Suv or AracTipi.Motosiklet, ParkYeriTipi.Standart or ParkYeriTipi.Vip) => true,
        _ => false,
    };

    private static int UyumOnceligi(AracTipi aracTipi, ParkYeriTipi yerTipi) => (aracTipi, yerTipi) switch
    {
        (AracTipi.Engelli, ParkYeriTipi.Engelli) => 0,
        (AracTipi.Elektrikli, ParkYeriTipi.Elektrikli) => 0,
        (AracTipi.Otomobil or AracTipi.Suv or AracTipi.Motosiklet, ParkYeriTipi.Standart) => 0,
        _ => 1,
    };
}
