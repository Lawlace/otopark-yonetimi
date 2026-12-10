using Cekirdek.Modeller;
using Microsoft.Extensions.Options;

namespace Cekirdek.Servisler;

/// <summary>
/// Kalış süresi, ücretsiz süre (grace period) ve araç tipine göre ilişkisel/özellik
/// desen eşleme kullanarak park ücreti hesaplar.
/// </summary>
public sealed class UcretlendirmeServisi(IOptions<OtoparkAyarlari> ayarSecenekleri)
{
    private readonly OtoparkAyarlari _ayarlar = (ayarSecenekleri ?? throw new ArgumentNullException(nameof(ayarSecenekleri))).Value;

    public decimal Hesapla(DateTimeOffset girisZamani, DateTimeOffset cikisZamani, AracTipi aracTipi)
    {
        if (cikisZamani < girisZamani)
            throw new ArgumentOutOfRangeException(nameof(cikisZamani), cikisZamani, "Çıkış zamanı giriş zamanından önce olamaz.");

        if (!Enum.IsDefined(aracTipi))
            throw new ArgumentOutOfRangeException(nameof(aracTipi), aracTipi, "Geçersiz araç tipi.");

        double kalisDakika = (cikisZamani - girisZamani).TotalMinutes;
        if (kalisDakika <= _ayarlar.UcretsizDakika)
            return 0m;

        int ucretliSaat = (int)Math.Ceiling(kalisDakika / 60d);

        // İlişkisel desen eşleme ile kademeli saat indirimi
        decimal sureCarpani = ucretliSaat switch
        {
            <= 1 => 1.0m,
            <= 4 => 0.95m,
            <= 12 => 0.85m,
            _ => 0.75m,
        };

        // Araç tipine göre tarife katsayısı
        decimal aracCarpani = aracTipi switch
        {
            AracTipi.Motosiklet => 0.6m,
            AracTipi.Engelli => 0.5m,
            AracTipi.Otomobil => 1.0m,
            AracTipi.Elektrikli => 1.1m,
            AracTipi.Suv => 1.2m,
            _ => 1.0m,
        };

        decimal tutar = ucretliSaat * _ayarlar.SaatlikUcret * sureCarpani * aracCarpani;
        return Math.Round(tutar, 2, MidpointRounding.AwayFromZero);
    }
}
