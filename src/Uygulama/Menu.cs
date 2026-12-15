using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging;

namespace Uygulama;

public sealed class Menu(
    ParkYeriServisi parkYerleri,
    BiletServisi biletler,
    TimeProvider saat,
    ILogger<Menu> gunluk)
{
    public async Task CalistirAsync(CancellationToken iptal)
    {
        biletler.KapasiteDoldu += KapasiteUyarisiYaz;
        gunluk.LogInformation("Otopark Yönetim Sistemi başlatıldı.");

        try
        {
            while (!iptal.IsCancellationRequested)
            {
                Console.WriteLine();
                Console.WriteLine("=== Otopark Yönetim Sistemi ===");
                Console.WriteLine("1) Varsayılan otoparkı hazırla (10 park yeri)");
                Console.WriteLine("2) Yeni park yeri ekle");
                Console.WriteLine("3) Doluluk durumunu görüntüle");
                Console.WriteLine("4) Tüm park yerlerini listele");
                Console.WriteLine("5) Araç girişi yap (Check-In)");
                Console.WriteLine("6) Araç çıkışı yap (Check-Out)");
                Console.WriteLine("7) Aktif biletleri listele");
                Console.WriteLine("8) Günlük ciro raporu");
                Console.WriteLine("0) Çıkış");
                Console.Write("Seçiminiz: ");

                string? secim = Console.ReadLine();
                if (secim is null or "0")
                    break;

                switch (secim.Trim())
                {
                    case "1":
                        await VarsayilanOtoparkiHazirlaAsync(iptal);
                        break;
                    case "2":
                        await ParkYeriEkleAsync(iptal);
                        break;
                    case "3":
                        await DolulukDurumuGosterAsync(iptal);
                        break;
                    case "4":
                        await ParkYerleriniListeleAsync(iptal);
                        break;
                    case "5":
                        await AracGirisiYapAsync(iptal);
                        break;
                    case "6":
                        await AracCikisiYapAsync(iptal);
                        break;
                    case "7":
                        await AktifBiletleriListeleAsync(iptal);
                        break;
                    case "8":
                        await GunlukCiroRaporuGosterAsync(iptal);
                        break;
                    default:
                        Console.WriteLine("Geçersiz seçim.");
                        break;
                }
            }
        }
        finally
        {
            biletler.KapasiteDoldu -= KapasiteUyarisiYaz;
            gunluk.LogInformation("Otopark Yönetim Sistemi kapatılıyor.");
        }
    }

    private static void KapasiteUyarisiYaz(object? gonderen, KapasiteDolduOlayi olay)
    {
        Console.WriteLine(
            $"[UYARI] {olay.SubeKodu} şubesinde doluluk %{olay.DolulukOrani:F1} ({olay.DoluYer}/{olay.ToplamYer}) - %{olay.EsikYuzdesi} eşiği aşıldı!");
    }

    private async Task VarsayilanOtoparkiHazirlaAsync(CancellationToken iptal)
    {
        Sonuc<int> sonuc = await parkYerleri.VarsayilanOtoparkiHazirlaAsync(iptal);
        string mesaj = sonuc switch
        {
            Basarili<int>(var adet) => $"Varsayılan otopark {adet} park yeri ile hazırlandı.",
            Hatali<int>(var neden) => $"İşlem yapılamadı: {neden}",
            _ => throw new InvalidOperationException("Beklenmeyen sonuç türü."),
        };

        Console.WriteLine(mesaj);
    }

    private async Task ParkYeriEkleAsync(CancellationToken iptal)
    {
        Console.Write("Park yeri numarası (örn. B-01): ");
        string? numara = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(numara))
        {
            Console.WriteLine("Park yeri numarası boş olamaz.");
            return;
        }

        Console.WriteLine("Park yeri tipi: 1) Standart  2) Engelli  3) Elektrikli  4) VIP");
        Console.Write("Tip seçimi: ");
        string? tipGirdisi = Console.ReadLine();

        if (!int.TryParse(tipGirdisi, out int tipDegeri) || !Enum.IsDefined((ParkYeriTipi)tipDegeri))
        {
            Console.WriteLine("Geçersiz park yeri tipi.");
            return;
        }

        Sonuc<ParkYeri> sonuc = await parkYerleri.ParkYeriEkleAsync(
            yerNumarasi: numara,
            tip: (ParkYeriTipi)tipDegeri,
            iptal: iptal);

        string mesaj = sonuc switch
        {
            Basarili<ParkYeri>(var yer) => $"Eklendi: {yer.SubeKodu} / {yer.BolgeAdi} / {yer.YerNumarasi} ({yer.Tip})",
            Hatali<ParkYeri>(var neden) => $"Eklenemedi: {neden}",
            _ => throw new InvalidOperationException("Beklenmeyen sonuç türü."),
        };

        Console.WriteLine(mesaj);
    }

    private async Task DolulukDurumuGosterAsync(CancellationToken iptal)
    {
        DolulukOzeti ozet = await parkYerleri.DolulukDurumuGetirAsync(iptal: iptal);

        Console.WriteLine($"Şube: {ozet.SubeKodu} | Toplam: {ozet.ToplamYer} | Dolu: {ozet.DoluYer} | Boş: {ozet.BosYer} | Doluluk: %{ozet.DolulukOrani:F1}");
        foreach (TipDolulukDetayi detay in ozet.TipDagilimi)
        {
            Console.WriteLine($"  - {detay.Tip}: Toplam {detay.Toplam}, Dolu {detay.Dolu}, Boş {detay.Bos}");
        }
    }

    private async Task ParkYerleriniListeleAsync(CancellationToken iptal)
    {
        IReadOnlyList<ParkYeri> yerler = await parkYerleri.TumYerleriListeleAsync(iptal: iptal);
        if (yerler.Count == 0)
        {
            Console.WriteLine("Kayıtlı park yeri yok. Önce 1. seçenekle varsayılan otoparkı hazırlayabilirsiniz.");
            return;
        }

        foreach (ParkYeri yer in yerler)
        {
            string durum = yer.DoluMu ? "DOLU" : "BOŞ";
            Console.WriteLine($"  {yer.SubeKodu} | {yer.BolgeAdi} | {yer.YerNumarasi} | {yer.Tip} | {durum}");
        }
    }

    private async Task AracGirisiYapAsync(CancellationToken iptal)
    {
        Console.Write("Plaka (örn. 03 ABC 123): ");
        string? plaka = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(plaka))
        {
            Console.WriteLine("Plaka boş olamaz.");
            return;
        }

        Console.WriteLine("Araç tipi: 1) Otomobil  2) SUV  3) Motosiklet  4) Engelli  5) Elektrikli");
        Console.Write("Tip seçimi: ");
        string? tipGirdisi = Console.ReadLine();

        if (!int.TryParse(tipGirdisi, out int tipDegeri) || !Enum.IsDefined((AracTipi)tipDegeri))
        {
            Console.WriteLine("Geçersiz araç tipi.");
            return;
        }

        Sonuc<Bilet> sonuc = await biletler.GirisYapAsync(
            plaka: plaka,
            aracTipi: (AracTipi)tipDegeri,
            iptal: iptal);

        string mesaj = sonuc switch
        {
            Basarili<Bilet>(var b) => $"Giriş onaylandı | Bilet: {b.Id.ToString()[..8]} | Plaka: {b.Plaka} | Giriş: {b.GirisZamani.ToLocalTime():HH:mm}",
            Hatali<Bilet>(var neden) => $"Giriş yapılamadı: {neden}",
            _ => throw new InvalidOperationException("Beklenmeyen sonuç türü."),
        };

        Console.WriteLine(mesaj);
    }

    private async Task AracCikisiYapAsync(CancellationToken iptal)
    {
        Console.Write("Çıkış yapacak araç plakası: ");
        string? plaka = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(plaka))
        {
            Console.WriteLine("Plaka boş olamaz.");
            return;
        }

        Sonuc<CikisMakbuzu> sonuc = await biletler.CikisYapAsync(plaka, iptal: iptal);
        string mesaj = sonuc switch
        {
            Basarili<CikisMakbuzu>(var makbuz) => $"Çıkış tamamlandı | Plaka: {makbuz.Bilet.Plaka} | Tutar: {makbuz.Bilet.HesaplananUcret:F2} TL | Makbuz: {makbuz.Odeme.MakbuzNo}",
            Hatali<CikisMakbuzu>(var neden) => $"Çıkış yapılamadı: {neden}",
            _ => throw new InvalidOperationException("Beklenmeyen sonuç türü."),
        };

        Console.WriteLine(mesaj);
    }

    private async Task AktifBiletleriListeleAsync(CancellationToken iptal)
    {
        IReadOnlyList<Bilet> aktifler = await biletler.AktifBiletleriListeleAsync(iptal: iptal);
        if (aktifler.Count == 0)
        {
            Console.WriteLine("Şu anda otoparkta aktif araç yok.");
            return;
        }

        foreach (Bilet b in aktifler)
        {
            Console.WriteLine($"  {b.Plaka} | {b.AracTipi} | {b.SubeKodu} | Giriş: {b.GirisZamani.ToLocalTime():dd.MM.yyyy HH:mm}");
        }
    }

    private async Task GunlukCiroRaporuGosterAsync(CancellationToken iptal)
    {
        DateOnly bugun = DateOnly.FromDateTime(saat.GetUtcNow().UtcDateTime);
        GunlukCiroOzeti rapor = await biletler.GunlukCiroRaporuGetirAsync(bugun, iptal);

        Console.WriteLine($"Tarih: {rapor.Tarih:dd.MM.yyyy} | İşlem: {rapor.TamamlananIslemAdedi} | Toplam Ciro: {rapor.ToplamCiro:F2} TL | Ort. Kalış: {rapor.OrtalamaKalisDakika:F1} dk");
        foreach (AracTipiCiroDetayi detay in rapor.AracTipiDagilimi)
        {
            Console.WriteLine($"  - {detay.AracTipi}: {detay.IslemAdedi} araç, {detay.ToplamCiro:F2} TL");
        }
    }
}
