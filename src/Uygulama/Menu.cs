using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging;

namespace Uygulama;

public sealed class Menu(ParkYeriServisi parkYerleri, ILogger<Menu> gunluk)
{
    public async Task CalistirAsync(CancellationToken iptal)
    {
        gunluk.LogInformation("Otopark Yönetim Sistemi başlatıldı.");

        while (!iptal.IsCancellationRequested)
        {
            Console.WriteLine();
            Console.WriteLine("=== Otopark Yönetim Sistemi ===");
            Console.WriteLine("1) Varsayılan otoparkı hazırla (10 park yeri)");
            Console.WriteLine("2) Yeni park yeri ekle");
            Console.WriteLine("3) Doluluk durumunu görüntüle");
            Console.WriteLine("4) Tüm park yerlerini listele");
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
                default:
                    Console.WriteLine("Geçersiz seçim.");
                    break;
            }
        }

        gunluk.LogInformation("Otopark Yönetim Sistemi kapatılıyor.");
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
}
