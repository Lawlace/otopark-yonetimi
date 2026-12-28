using System.Globalization;
using Cekirdek.Modeller;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cekirdek.Servisler;

/// <summary>
/// Özellik bayrağına (AbonelikAktif) bağlı olarak aylık, yıllık ve VIP abonelikleri yönetir.
/// </summary>
public sealed class AbonelikServisi(
    IDepo<Abonelik> abonelikDeposu,
    IOptions<OtoparkAyarlari> ayarSecenekleri,
    TimeProvider saat,
    ILogger<AbonelikServisi> gunluk,
    IDenetimKuyrugu? denetimKuyrugu = null)
{
    private readonly IDepo<Abonelik> _depo = abonelikDeposu ?? throw new ArgumentNullException(nameof(abonelikDeposu));
    private readonly OtoparkAyarlari _ayarlar = (ayarSecenekleri ?? throw new ArgumentNullException(nameof(ayarSecenekleri))).Value;
    private readonly TimeProvider _saat = saat ?? throw new ArgumentNullException(nameof(saat));
    private readonly ILogger<AbonelikServisi> _gunluk = gunluk ?? throw new ArgumentNullException(nameof(gunluk));
    private readonly IDenetimKuyrugu? _denetimKuyrugu = denetimKuyrugu;

    public async Task<Sonuc<Abonelik>> AbonelikOlusturAsync(
        string plaka,
        string musteriAdi,
        AbonelikPlani plan,
        CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);
        ArgumentException.ThrowIfNullOrWhiteSpace(musteriAdi);

        if (!Enum.IsDefined(plan))
            throw new ArgumentOutOfRangeException(nameof(plan), plan, "Geçersiz abonelik planı.");

        if (!_ayarlar.AbonelikAktif)
            return new Hatali<Abonelik>("Abonelik modülü yapılandırmada devre dışı (Otopark:AbonelikAktif = false).");

        string duzenliPlaka = PlakaDuzenle(plaka);
        DateTimeOffset simdi = _saat.GetUtcNow();
        IReadOnlyList<Abonelik> mevcutlar = await _depo.OkuAsync(iptal);

        bool zatenAktif = mevcutlar.Any(a =>
            a.AktifMi &&
            a.BitisTarihi >= simdi &&
            a.Plaka.Equals(duzenliPlaka, StringComparison.OrdinalIgnoreCase));

        if (zatenAktif)
            return new Hatali<Abonelik>($"'{duzenliPlaka}' plakası için zaten geçerli bir abonelik bulunuyor.");

        decimal indirim = PlanIndirimOrani(plan);
        int sureGun = PlanSuresiGun(plan);

        var yeniAbonelik = new Abonelik(
            Id: Guid.NewGuid(),
            Plaka: duzenliPlaka,
            MusteriAdi: musteriAdi.Trim(),
            Plan: plan,
            IndirimOrani: indirim,
            BaslangicTarihi: simdi,
            BitisTarihi: simdi.AddDays(sureGun),
            AktifMi: true);

        List<Abonelik> guncelListe = [.. mevcutlar, yeniAbonelik];
        await _depo.YazAsync(guncelListe, iptal);

        _gunluk.LogInformation("Abonelik oluşturuldu: {Plaka} | {Plan} (%{Indirim:F0}) | Bitiş: {Bitis:yyyy-MM-dd}",
            yeniAbonelik.Plaka, yeniAbonelik.Plan, yeniAbonelik.IndirimOrani * 100m, yeniAbonelik.BitisTarihi);

        if (_denetimKuyrugu is not null)
        {
            await _denetimKuyrugu.KaydetAsync(
                DenetimOlayTipi.AbonelikOlusturuldu,
                _ayarlar.VarsayilanSubeKodu,
                yeniAbonelik.Plaka,
                string.Create(CultureInfo.InvariantCulture, $"Plan: {yeniAbonelik.Plan} (%{yeniAbonelik.IndirimOrani * 100m:F0}) | Müşteri: {yeniAbonelik.MusteriAdi}"),
                iptal);
        }

        return new Basarili<Abonelik>(yeniAbonelik);
    }

    public async Task<Sonuc<Abonelik>> AbonelikIptalEtAsync(string plaka, CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);

        if (!_ayarlar.AbonelikAktif)
            return new Hatali<Abonelik>("Abonelik modülü yapılandırmada devre dışı (Otopark:AbonelikAktif = false).");

        string duzenliPlaka = PlakaDuzenle(plaka);
        IReadOnlyList<Abonelik> mevcutlar = await _depo.OkuAsync(iptal);

        Abonelik? aktif = mevcutlar.FirstOrDefault(a =>
            a.AktifMi && a.Plaka.Equals(duzenliPlaka, StringComparison.OrdinalIgnoreCase));

        if (aktif is null)
            return new Hatali<Abonelik>($"'{duzenliPlaka}' plakası için aktif abonelik bulunamadı.");

        Abonelik iptalEdilen = aktif with { AktifMi = false };
        List<Abonelik> guncelListe =
        [
            .. mevcutlar.Select(a => a.Id == aktif.Id ? iptalEdilen : a),
        ];

        await _depo.YazAsync(guncelListe, iptal);

        _gunluk.LogInformation("Abonelik iptal edildi: {Plaka} ({Plan})",
            iptalEdilen.Plaka, iptalEdilen.Plan);

        if (_denetimKuyrugu is not null)
        {
            await _denetimKuyrugu.KaydetAsync(
                DenetimOlayTipi.AbonelikIptalEdildi,
                _ayarlar.VarsayilanSubeKodu,
                iptalEdilen.Plaka,
                $"Abonelik iptal edildi ({iptalEdilen.Plan})",
                iptal);
        }

        return new Basarili<Abonelik>(iptalEdilen);
    }

    public async Task<Abonelik?> AktifAbonelikBulAsync(string plaka, CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);

        if (!_ayarlar.AbonelikAktif)
            return null;

        string duzenliPlaka = PlakaDuzenle(plaka);
        DateTimeOffset simdi = _saat.GetUtcNow();
        IReadOnlyList<Abonelik> mevcutlar = await _depo.OkuAsync(iptal);

        return mevcutlar.FirstOrDefault(a =>
            a.AktifMi &&
            a.BaslangicTarihi <= simdi &&
            a.BitisTarihi >= simdi &&
            a.Plaka.Equals(duzenliPlaka, StringComparison.OrdinalIgnoreCase));
    }

    public async Task<IReadOnlyList<Abonelik>> AktifAbonelikleriListeleAsync(CancellationToken iptal = default)
    {
        if (!_ayarlar.AbonelikAktif)
            return [];

        DateTimeOffset simdi = _saat.GetUtcNow();
        IReadOnlyList<Abonelik> mevcutlar = await _depo.OkuAsync(iptal);

        return
        [
            .. mevcutlar
                .Where(a => a.AktifMi && a.BitisTarihi >= simdi)
                .OrderBy(a => a.BitisTarihi)
                .ThenBy(a => a.Plaka, StringComparer.Ordinal),
        ];
    }

    public async Task<IReadOnlyList<AbonelikPlanOzeti>> PlanBazliOzetGetirAsync(CancellationToken iptal = default)
    {
        if (!_ayarlar.AbonelikAktif)
            return [];

        DateTimeOffset simdi = _saat.GetUtcNow();
        IReadOnlyList<Abonelik> mevcutlar = await _depo.OkuAsync(iptal);

        return
        [
            .. mevcutlar
                .Where(a => a.AktifMi && a.BitisTarihi >= simdi)
                .GroupBy(a => a.Plan)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key)
                .Select(g => new AbonelikPlanOzeti(g.Key, g.Count())),
        ];
    }

    public static decimal PlanIndirimOrani(AbonelikPlani plan) => plan switch
    {
        AbonelikPlani.Aylik => 0.50m,
        AbonelikPlani.Yillik => 0.75m,
        AbonelikPlani.Vip => 1.00m,
        _ => throw new ArgumentOutOfRangeException(nameof(plan), plan, "Geçersiz abonelik planı."),
    };

    public static int PlanSuresiGun(AbonelikPlani plan) => plan switch
    {
        AbonelikPlani.Aylik => 30,
        AbonelikPlani.Yillik => 365,
        AbonelikPlani.Vip => 365,
        _ => throw new ArgumentOutOfRangeException(nameof(plan), plan, "Geçersiz abonelik planı."),
    };

    private static string PlakaDuzenle(string plaka) =>
        string.Join(' ', plaka.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
