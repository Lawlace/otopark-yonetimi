namespace Testler;

/// <summary>
/// Testlerde zamanı deterministik olarak ilerletebilmek için sahte TimeProvider.
/// </summary>
internal sealed class SahteSaat(DateTimeOffset baslangic) : TimeProvider
{
    private DateTimeOffset _simdi = baslangic;

    public override DateTimeOffset GetUtcNow() => _simdi;

    public void Ilerlet(TimeSpan sure) => _simdi = _simdi.Add(sure);
}
