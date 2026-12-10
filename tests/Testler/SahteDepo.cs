using Cekirdek;

namespace Testler;

/// <summary>
/// Servis testlerinin dosya sistemine bağımlı olmadan çalışması için bellekte tutulan sahte depo.
/// </summary>
internal sealed class SahteDepo<T>(IEnumerable<T>? baslangic = null) : IDepo<T>
{
    private List<T> _ogeler = baslangic is null ? [] : [.. baslangic];

    public Task<IReadOnlyList<T>> OkuAsync(CancellationToken iptal = default)
    {
        iptal.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<T>>([.. _ogeler]);
    }

    public Task YazAsync(IReadOnlyList<T> ogeler, CancellationToken iptal = default)
    {
        iptal.ThrowIfCancellationRequested();
        _ogeler = [.. ogeler];
        return Task.CompletedTask;
    }
}
