using System.Globalization;
using Cekirdek.Modeller;
using Microsoft.Extensions.Logging;

namespace Cekirdek.Servisler;

/// <summary>
/// Ödeme alma, makbuz üretimi, iade ve ödeme yöntemine göre günlük raporlama işlemlerini yönetir.
/// </summary>
public sealed class OdemeServisi(
    IDepo<Odeme> odemeDeposu,
    TimeProvider saat,
    ILogger<OdemeServisi> gunluk,
    IDenetimKuyrugu? denetimKuyrugu = null)
{
    private readonly IDepo<Odeme> _odemeDeposu = odemeDeposu ?? throw new ArgumentNullException(nameof(odemeDeposu));
    private readonly TimeProvider _saat = saat ?? throw new ArgumentNullException(nameof(saat));
    private readonly ILogger<OdemeServisi> _gunluk = gunluk ?? throw new ArgumentNullException(nameof(gunluk));
    private readonly IDenetimKuyrugu? _denetimKuyrugu = denetimKuyrugu;

    public async Task<Sonuc<Odeme>> OdemeAlAsync(
        Guid biletId,
        string plaka,
        decimal tutar,
        OdemeYontemi yontem,
        CancellationToken iptal = default)
    {
        if (biletId == Guid.Empty)
            throw new ArgumentException("Bilet kimliği boş olamaz.", nameof(biletId));

        ArgumentException.ThrowIfNullOrWhiteSpace(plaka);
        ArgumentOutOfRangeException.ThrowIfNegative(tutar);

        if (!Enum.IsDefined(yontem))
            throw new ArgumentOutOfRangeException(nameof(yontem), yontem, "Geçersiz ödeme yöntemi.");

        IReadOnlyList<Odeme> mevcutlar = await _odemeDeposu.OkuAsync(iptal);

        bool zatenOdenmis = mevcutlar.Any(o => o.BiletId == biletId && o.Durum == OdemeDurumu.Odendi);
        if (zatenOdenmis)
            return new Hatali<Odeme>("Bu bilet için zaten tamamlanmış bir ödeme kaydı bulunuyor.");

        DateTimeOffset simdi = _saat.GetUtcNow();
        Guid odemeId = Guid.NewGuid();
        string duzenliPlaka = string.Join(' ', plaka.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        string makbuzNo = string.Create(
            CultureInfo.InvariantCulture,
            $"MKB-{simdi:yyyyMMdd}-{odemeId.ToString("N")[..8].ToUpperInvariant()}");

        var yeniOdeme = new Odeme(
            Id: odemeId,
            BiletId: biletId,
            Plaka: duzenliPlaka,
            Tutar: Math.Round(tutar, 2, MidpointRounding.AwayFromZero),
            Yontem: yontem,
            Durum: OdemeDurumu.Odendi,
            MakbuzNo: makbuzNo,
            IslemZamani: simdi);

        List<Odeme> guncelListe = [.. mevcutlar, yeniOdeme];
        await _odemeDeposu.YazAsync(guncelListe, iptal);

        _gunluk.LogInformation("Ödeme alındı: {MakbuzNo} | {Plaka} | {Tutar:F2} TL ({Yontem})",
            yeniOdeme.MakbuzNo, yeniOdeme.Plaka, yeniOdeme.Tutar, yeniOdeme.Yontem);

        if (_denetimKuyrugu is not null)
        {
            await _denetimKuyrugu.KaydetAsync(
                DenetimOlayTipi.OdemeAlindi,
                "MERKEZ",
                yeniOdeme.Plaka,
                string.Create(CultureInfo.InvariantCulture, $"Makbuz: {yeniOdeme.MakbuzNo} | {yeniOdeme.Tutar:F2} TL ({yeniOdeme.Yontem})"),
                iptal);
        }

        return new Basarili<Odeme>(yeniOdeme);
    }

    public async Task<Sonuc<Odeme>> IadeYapAsync(string makbuzNo, CancellationToken iptal = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(makbuzNo);

        string arananMakbuz = makbuzNo.Trim();
        IReadOnlyList<Odeme> mevcutlar = await _odemeDeposu.OkuAsync(iptal);

        Odeme? hedef = mevcutlar.FirstOrDefault(o =>
            o.MakbuzNo.Equals(arananMakbuz, StringComparison.OrdinalIgnoreCase));

        if (hedef is null)
            return new Hatali<Odeme>($"'{arananMakbuz}' numaralı makbuz bulunamadı.");

        if (hedef.Durum == OdemeDurumu.IadeEdildi)
            return new Hatali<Odeme>($"'{hedef.MakbuzNo}' numaralı ödeme zaten iade edilmiş.");

        Odeme iadeEdilen = hedef with { Durum = OdemeDurumu.IadeEdildi };
        List<Odeme> guncelListe =
        [
            .. mevcutlar.Select(o => o.Id == hedef.Id ? iadeEdilen : o),
        ];

        await _odemeDeposu.YazAsync(guncelListe, iptal);

        _gunluk.LogInformation("Ödeme iade edildi: {MakbuzNo} | {Tutar:F2} TL",
            iadeEdilen.MakbuzNo, iadeEdilen.Tutar);

        if (_denetimKuyrugu is not null)
        {
            await _denetimKuyrugu.KaydetAsync(
                DenetimOlayTipi.OdemeIadesi,
                "MERKEZ",
                iadeEdilen.Plaka,
                string.Create(CultureInfo.InvariantCulture, $"İade: {iadeEdilen.MakbuzNo} | {iadeEdilen.Tutar:F2} TL"),
                iptal);
        }

        return new Basarili<Odeme>(iadeEdilen);
    }

    public async Task<IReadOnlyList<OdemeYontemiOzeti>> OdemeYontemineGoreOzetGetirAsync(
        DateOnly tarih,
        CancellationToken iptal = default)
    {
        IReadOnlyList<Odeme> mevcutlar = await _odemeDeposu.OkuAsync(iptal);

        return
        [
            .. mevcutlar
                .Where(o =>
                    o.Durum == OdemeDurumu.Odendi &&
                    DateOnly.FromDateTime(o.IslemZamani.UtcDateTime) == tarih)
                .GroupBy(o => o.Yontem)
                .OrderByDescending(g => g.Sum(x => x.Tutar))
                .Select(g => new OdemeYontemiOzeti(
                    Yontem: g.Key,
                    IslemAdedi: g.Count(),
                    ToplamTutar: g.Sum(x => x.Tutar))),
        ];
    }
}
