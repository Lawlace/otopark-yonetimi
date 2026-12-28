using Cekirdek;
using Cekirdek.Servisler;
using Microsoft.Extensions.Hosting;

namespace Uygulama;

/// <summary>
/// Denetim kanalına bırakılan kayıtları uygulama yaşam döngüsü boyunca arka planda işler
/// ve kapanışta kuyrukta bekleyen tüm kayıtların diske boşaltılmasını garanti eder.
/// </summary>
public sealed class DenetimArkaPlanServisi(
    DenetimServisi denetimServisi,
    IDenetimKuyrugu kuyruk) : BackgroundService
{
    private readonly DenetimServisi _denetimServisi = denetimServisi ?? throw new ArgumentNullException(nameof(denetimServisi));
    private readonly IDenetimKuyrugu _kuyruk = kuyruk ?? throw new ArgumentNullException(nameof(kuyruk));

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        _denetimServisi.KuyruguIsleAsync(CancellationToken.None);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _kuyruk.Tamamla();
        await base.StopAsync(cancellationToken);
    }
}
