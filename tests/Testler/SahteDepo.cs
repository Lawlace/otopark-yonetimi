using Cekirdek;

namespace Testler;

/// <summary>
/// Servis testlerinin dosya sistemine bağımlı olmadan çalışması, yazma sayısının ölçülmesi
/// ve eşzamanlılık (race condition) senaryolarının sınanması için bellekte tutulan sahte depo.
/// </summary>
internal sealed class SahteDepo<T>(IEnumerable<T>? baslangic = null, TimeSpan gecikme = default) : IDepo<T>
{
    private readonly Lock _kilit = new();
    private readonly TimeSpan _gecikme = gecikme;
    private List<T> _ogeler = baslangic is null ? [] : [.. baslangic];
    private int _yazmaSayisi;

    public int YazmaSayisi => Volatile.Read(ref _yazmaSayisi);

    public async Task<IReadOnlyList<T>> OkuAsync(CancellationToken iptal = default)
    {
        iptal.ThrowIfCancellationRequested();
        if (_gecikme > TimeSpan.Zero)
            await Task.Delay(_gecikme, iptal);

        lock (_kilit)
        {
            return [.. _ogeler];
        }
    }

    public async Task YazAsync(IReadOnlyList<T> ogeler, CancellationToken iptal = default)
    {
        iptal.ThrowIfCancellationRequested();
        if (_gecikme > TimeSpan.Zero)
            await Task.Delay(_gecikme, iptal);

        lock (_kilit)
        {
            _ogeler = [.. ogeler];
            Interlocked.Increment(ref _yazmaSayisi);
        }
    }
}
