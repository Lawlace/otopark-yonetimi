using Cekirdek.Modeller;
using Microsoft.Extensions.Logging;

namespace Cekirdek.Servisler;

/// <summary>
/// Denetim kanalındaki kayıtları arka planda tüketerek kalıcı depoya yazar ve denetim raporlarını üretir.
/// </summary>
public sealed class DenetimServisi(
    IDenetimKuyrugu kuyruk,
    IDepo<DenetimKaydi> depo,
    ILogger<DenetimServisi> gunluk)
{
    private readonly IDenetimKuyrugu _kuyruk = kuyruk ?? throw new ArgumentNullException(nameof(kuyruk));
    private readonly IDepo<DenetimKaydi> _depo = depo ?? throw new ArgumentNullException(nameof(depo));
    private readonly ILogger<DenetimServisi> _gunluk = gunluk ?? throw new ArgumentNullException(nameof(gunluk));

    public async Task KuyruguIsleAsync(CancellationToken iptal = default)
    {
        await foreach (DenetimKaydi kayit in _kuyruk.OkuyucuAsync(iptal))
        {
            IReadOnlyList<DenetimKaydi> mevcutlar = await _depo.OkuAsync(iptal);
            List<DenetimKaydi> guncelListe = [.. mevcutlar, kayit];
            await _depo.YazAsync(guncelListe, iptal);

            _gunluk.LogInformation("Denetim kaydı işlendi: {OlayTipi} | {Sube} | {Aciklama}",
                kayit.OlayTipi, kayit.SubeKodu, kayit.Aciklama);
        }
    }

    public async Task<IReadOnlyList<DenetimKaydi>> SonKayitlariGetirAsync(
        int adet = 20,
        CancellationToken iptal = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(adet);

        IReadOnlyList<DenetimKaydi> mevcutlar = await _depo.OkuAsync(iptal);

        return
        [
            .. mevcutlar
                .OrderByDescending(k => k.Zaman)
                .Take(adet),
        ];
    }

    public async Task<IReadOnlyList<DenetimOlayOzeti>> OlayTipineGoreOzetGetirAsync(
        CancellationToken iptal = default)
    {
        IReadOnlyList<DenetimKaydi> mevcutlar = await _depo.OkuAsync(iptal);

        return
        [
            .. mevcutlar
                .GroupBy(k => k.OlayTipi)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key)
                .Select(g => new DenetimOlayOzeti(g.Key, g.Count())),
        ];
    }
}
