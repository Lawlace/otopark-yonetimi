using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Cekirdek.Modeller;

namespace Cekirdek.Servisler;

/// <summary>
/// System.Threading.Channels (sınırlı kapasiteli Channel) kullanarak çoklu üretici - tek tüketici
/// yapısında arka plan denetim kuyruğu ve toplu okuma (batching) desteği sağlar.
/// </summary>
public sealed class DenetimKanali : IDenetimKuyrugu
{
    private readonly Channel<DenetimKaydi> _kanal;
    private readonly TimeProvider _saat;
    private volatile bool _tamamlandi;

    public DenetimKanali(TimeProvider saat, int kapasite = 256)
    {
        ArgumentNullException.ThrowIfNull(saat);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(kapasite);

        _saat = saat;
        _kanal = Channel.CreateBounded<DenetimKaydi>(new BoundedChannelOptions(kapasite)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
        });
    }

    public async ValueTask KaydetAsync(
        DenetimOlayTipi olayTipi,
        string subeKodu,
        string? plaka,
        string aciklama,
        CancellationToken iptal = default)
    {
        if (!Enum.IsDefined(olayTipi))
            throw new ArgumentOutOfRangeException(nameof(olayTipi), olayTipi, "Geçersiz denetim olay tipi.");

        ArgumentException.ThrowIfNullOrWhiteSpace(subeKodu);
        ArgumentException.ThrowIfNullOrWhiteSpace(aciklama);

        if (_tamamlandi)
            throw new InvalidOperationException("Denetim kanalı kapatıldığı için yeni kayıt eklenemez.");

        string? duzenliPlaka = PlakaYardimcisi.DuzenleVeyaBos(plaka);

        var kayit = new DenetimKaydi(
            Id: Guid.NewGuid(),
            OlayTipi: olayTipi,
            SubeKodu: subeKodu.Trim().ToUpperInvariant(),
            Plaka: duzenliPlaka,
            Aciklama: aciklama.Trim(),
            Zaman: _saat.GetUtcNow());

        try
        {
            await _kanal.Writer.WriteAsync(kayit, iptal);
        }
        catch (ChannelClosedException ex)
        {
            throw new InvalidOperationException("Denetim kanalı kapatıldığı için yeni kayıt eklenemez.", ex);
        }
    }

    public IAsyncEnumerable<DenetimKaydi> OkuyucuAsync(CancellationToken iptal = default) =>
        _kanal.Reader.ReadAllAsync(iptal);

    public async IAsyncEnumerable<IReadOnlyList<DenetimKaydi>> TopluOkuyucuAsync(
        int azamiTopluAdet = 32,
        [EnumeratorCancellation] CancellationToken iptal = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(azamiTopluAdet);

        while (await _kanal.Reader.WaitToReadAsync(iptal))
        {
            List<DenetimKaydi> paket = [];
            while (paket.Count < azamiTopluAdet && _kanal.Reader.TryRead(out DenetimKaydi? kayit))
            {
                paket.Add(kayit);
            }

            if (paket.Count > 0)
                yield return paket;
        }
    }

    public void Tamamla()
    {
        _tamamlandi = true;
        _kanal.Writer.TryComplete();
    }
}
