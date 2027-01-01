using Cekirdek.Modeller;
using Microsoft.Extensions.Logging;

namespace Cekirdek.Servisler;

/// <summary>
/// Denetim kanalındaki kayıtları arka planda toplu paketler (batch) halinde tüketerek
/// disk I/O sayısını azaltır ve denetim raporlarını üretir.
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
        await foreach (IReadOnlyList<DenetimKaydi> paket in _kuyruk.TopluOkuyucuAsync(iptal: iptal))
        {
            IReadOnlyList<DenetimKaydi> mevcutlar = await _depo.OkuAsync(iptal);
            List<DenetimKaydi> guncelListe = [.. mevcutlar, .. paket];
            await _depo.YazAsync(guncelListe, iptal);

            _gunluk.LogInformation("Denetim paketi işlendi: {PaketAdedi} kayıt eklendi (Toplam: {Toplam})",
                paket.Count, guncelListe.Count);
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
