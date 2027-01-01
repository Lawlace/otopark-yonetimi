using Cekirdek.Modeller;

namespace Cekirdek;

/// <summary>
/// Operasyonel denetim kayıtlarını üreticilerden arka plan tüketicisine asenkron ileten kuyruk soyutlaması.
/// </summary>
public interface IDenetimKuyrugu
{
    ValueTask KaydetAsync(
        DenetimOlayTipi olayTipi,
        string subeKodu,
        string? plaka,
        string aciklama,
        CancellationToken iptal = default);

    IAsyncEnumerable<DenetimKaydi> OkuyucuAsync(CancellationToken iptal = default);

    IAsyncEnumerable<IReadOnlyList<DenetimKaydi>> TopluOkuyucuAsync(
        int azamiTopluAdet = 32,
        CancellationToken iptal = default);

    void Tamamla();
}
