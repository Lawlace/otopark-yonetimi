using System.Threading.Channels;
using Cekirdek.Modeller;

namespace Cekirdek.Servisler;

/// <summary>
/// System.Threading.Channels (sınırlı kapasiteli Channel) kullanarak çoklu üretici - tek tüketici
/// yapısında arka plan denetim kuyruğu sağlar.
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

        string? duzenliPlaka = string.IsNullOrWhiteSpace(plaka)
            ? null
            : string.Join(' ', plaka.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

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

    public void Tamamla()
    {
        _tamamlandi = true;
        _kanal.Writer.TryComplete();
    }
}
