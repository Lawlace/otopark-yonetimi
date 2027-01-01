using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Uygulama;

public sealed class Menu(
    ParkYeriServisi parkYerleri,
    BiletServisi biletler,
    OdemeServisi odemeler,
    AbonelikServisi abonelikler,
    DenetimServisi denetimler,
    IOptions<OtoparkAyarlari> ayarSecenekleri,
    TimeProvider saat,
    ILogger<Menu> gunluk)
{
    private readonly OtoparkAyarlari _ayarlar = (ayarSecenekleri ?? throw new ArgumentNullException(nameof(ayarSecenekleri))).Value;
    private string _aktifSubeKodu = ayarSecenekleri.Value.VarsayilanSubeKodu;

    public async Task CalistirAsync(CancellationToken iptal)
    {
        biletler.KapasiteDoldu += KapasiteUyarisiYaz;
        gunluk.LogInformation("Otopark Yönetim Sistemi başlatıldı.");

        try
        {
            while (!iptal.IsCancellationRequested)
            {
                MenuyuYazdir();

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
                    case "9":
                        await OdemeIadesiYapAsync(iptal);
                        break;
                    case "10":
                        await OdemeYontemiRaporuGosterAsync(iptal);
                        break;
                    case "11":
                        await DenetimGunluguGosterAsync(iptal);
                        break;
                    case "12":
                        await AnlikUcretSorgulaAsync(iptal);
                        break;
                    case "13" when _ayarlar.CokluSubeAktif:
                        AktifSubeDegistir();
                        break;
                    case "14" when _ayarlar.AbonelikAktif:
                        await AbonelikOlusturAsync(iptal);
                        break;
                    case "15" when _ayarlar.AbonelikAktif:
                        await AbonelikIptalEtAsync(iptal);
                        break;
                    case "16" when _ayarlar.AbonelikAktif:
                        await AbonelikleriListeleAsync(iptal);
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

    private void MenuyuYazdir()
    {
        Console.WriteLine();
        string baslikEk = _ayarlar.CokluSubeAktif ? $" [Şube: {_aktifSubeKodu}]" : string.Empty;
        Console.WriteLine($"=== Otopark Yönetim Sistemi{baslikEk} ===");
        Console.WriteLine("1) Varsayılan otoparkı hazırla (10 park yeri)");
        Console.WriteLine("2) Yeni park yeri ekle");
        Console.WriteLine("3) Doluluk durumunu görüntüle");
        Console.WriteLine("4) Tüm park yerlerini listele");
        Console.WriteLine("5) Araç girişi yap (Check-In)");
        Console.WriteLine("6) Araç çıkışı yap (Check-Out / Kayıp Bilet)");
        Console.WriteLine("7) Aktif biletleri listele");
        Console.WriteLine("8) Günlük ciro raporu");
        Console.WriteLine("9) Ödeme iadesi yap (Makbuz No)");
        Console.WriteLine("10) Ödeme yöntemine göre günlük rapor");
        Console.WriteLine("11) Denetim günlüğünü görüntüle (Son kayıtlar)");
        Console.WriteLine("12) Plaka ile anlık tahmini ücret sorgula");

        if (_ayarlar.CokluSubeAktif)
        {
            Console.WriteLine("13) Aktif şube değiştir");
        }

        if (_ayarlar.AbonelikAktif)
        {
            Console.WriteLine("14) Yeni abonelik tanımla (Aylık / Yıllık / VIP)");
            Console.WriteLine("15) Abonelik iptal et");
            Console.WriteLine("16) Aktif abonelikleri ve plan özetini listele");
        }

        Console.WriteLine("0) Çıkış");
        Console.Write("Seçiminiz: ");
    }

    private static void KapasiteUyarisiYaz(object? gonderen, KapasiteDolduOlayi olay)
    {
        Console.WriteLine(
            $"[UYARI] {olay.SubeKodu} şubesinde doluluk %{olay.DolulukOrani:F1} ({olay.DoluYer}/{olay.ToplamYer}) - %{olay.EsikYuzdesi} eşiği aşıldı!");
    }

    private void AktifSubeDegistir()
    {
        string? girilen = ZorunluMetinOku(
            $"Yeni aktif şube kodu (mevcut: {_aktifSubeKodu}): ",
            "Şube kodu boş olamaz.");
        if (girilen is null)
            return;

        _aktifSubeKodu = girilen.ToUpperInvariant();
        Console.WriteLine($"Aktif şube '{_aktifSubeKodu}' olarak değiştirildi.");
    }

    private async Task VarsayilanOtoparkiHazirlaAsync(CancellationToken iptal)
    {
        Sonuc<int> sonuc = await parkYerleri.VarsayilanOtoparkiHazirlaAsync(iptal);
        SonucYazdir(
            sonuc,
            adet => $"Varsayılan otopark {adet} park yeri ile hazırlandı.",
            "İşlem yapılamadı");
    }

    private async Task ParkYeriEkleAsync(CancellationToken iptal)
    {
        string? bolgeAdi = null;
        if (_ayarlar.CokluSubeAktif)
        {
            Console.Write($"Bölge/Kat adı (boş bırakılırsa '{_ayarlar.VarsayilanBolgeAdi}'): ");
            bolgeAdi = Console.ReadLine();
        }

        string? numara = ZorunluMetinOku("Park yeri numarası (örn. B-01): ", "Park yeri numarası boş olamaz.");
        if (numara is null)
            return;

        ParkYeriTipi? tip = EnumSec<ParkYeriTipi>(
            "Park yeri tipi: 1) Standart  2) Engelli  3) Elektrikli  4) VIP",
            "Tip seçimi: ",
            "Geçersiz park yeri tipi.");
        if (tip is null)
            return;

        Sonuc<ParkYeri> sonuc = await parkYerleri.ParkYeriEkleAsync(
            yerNumarasi: numara,
            tip: tip.Value,
            subeKodu: _aktifSubeKodu,
            bolgeAdi: bolgeAdi,
            iptal: iptal);

        SonucYazdir(
            sonuc,
            yer => $"Eklendi: {yer.SubeKodu} / {yer.BolgeAdi} / {yer.YerNumarasi} ({yer.Tip})",
            "Eklenemedi");
    }

    private async Task DolulukDurumuGosterAsync(CancellationToken iptal)
    {
        DolulukOzeti ozet = await parkYerleri.DolulukDurumuGetirAsync(subeKodu: _aktifSubeKodu, iptal: iptal);

        Console.WriteLine($"Şube: {ozet.SubeKodu} | Toplam: {ozet.ToplamYer} | Dolu: {ozet.DoluYer} | Boş: {ozet.BosYer} | Doluluk: %{ozet.DolulukOrani:F1}");
        foreach (TipDolulukDetayi detay in ozet.TipDagilimi)
        {
            Console.WriteLine($"  - {detay.Tip}: Toplam {detay.Toplam}, Dolu {detay.Dolu}, Boş {detay.Bos}");
        }
    }

    private async Task ParkYerleriniListeleAsync(CancellationToken iptal)
    {
        IReadOnlyList<ParkYeri> yerler = await parkYerleri.TumYerleriListeleAsync(subeKodu: _aktifSubeKodu, iptal: iptal);
        if (yerler.Count == 0)
        {
            Console.WriteLine("Bu şubede kayıtlı park yeri yok.");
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
        string? plaka = ZorunluMetinOku("Plaka (örn. 03 ABC 123): ", "Plaka boş olamaz.");
        if (plaka is null)
            return;

        AracTipi? aracTipi = EnumSec<AracTipi>(
            "Araç tipi: 1) Otomobil  2) SUV  3) Motosiklet  4) Engelli  5) Elektrikli",
            "Tip seçimi: ",
            "Geçersiz araç tipi.");
        if (aracTipi is null)
            return;

        Sonuc<Bilet> sonuc = await biletler.GirisYapAsync(
            plaka: plaka,
            aracTipi: aracTipi.Value,
            subeKodu: _aktifSubeKodu,
            iptal: iptal);

        SonucYazdir(
            sonuc,
            b => $"Giriş onaylandı | Bilet: {b.Id.ToString()[..8]} | Şube: {b.SubeKodu} | Plaka: {b.Plaka} | Giriş: {b.GirisZamani.ToLocalTime():HH:mm}",
            "Giriş yapılamadı");
    }

    private async Task AracCikisiYapAsync(CancellationToken iptal)
    {
        string? plaka = ZorunluMetinOku("Çıkış yapacak araç plakası: ", "Plaka boş olamaz.");
        if (plaka is null)
            return;

        string yontemSecenekleri = _ayarlar.AbonelikAktif
            ? "Ödeme yöntemi: 1) Nakit  2) Kredi Kartı  3) HGS/OGS  4) Abonelik"
            : "Ödeme yöntemi: 1) Nakit  2) Kredi Kartı  3) HGS/OGS";

        OdemeYontemi? odemeYontemi = EnumSec<OdemeYontemi>(
            yontemSecenekleri,
            "Yöntem seçimi: ",
            "Geçersiz ödeme yöntemi.",
            secilen => _ayarlar.AbonelikAktif || secilen != OdemeYontemi.Abonelik);
        if (odemeYontemi is null)
            return;

        Console.Write("Kayıp bilet mi? (E/H): ");
        string? kayipGirdisi = Console.ReadLine();
        bool kayipBiletMi = string.Equals(kayipGirdisi?.Trim(), "E", StringComparison.OrdinalIgnoreCase);

        Sonuc<CikisMakbuzu> sonuc = await biletler.CikisYapAsync(
            plaka: plaka,
            odemeYontemi: odemeYontemi.Value,
            kayipBiletMi: kayipBiletMi,
            iptal: iptal);

        SonucYazdir(
            sonuc,
            m => $"Çıkış tamamlandı | Plaka: {m.Bilet.Plaka} | Tutar: {m.Bilet.HesaplananUcret:F2} TL | Yöntem: {m.Odeme.Yontem} | Makbuz: {m.Odeme.MakbuzNo}" +
                 (m.UygulananIndirimOrani > 0m ? $" [ABONELİK İNDİRİMİ: %{m.UygulananIndirimOrani * 100m:F0}]" : string.Empty) +
                 (m.Bilet.KayipBiletMi ? " [KAYIP BİLET]" : string.Empty),
            "Çıkış yapılamadı");
    }

    private async Task AktifBiletleriListeleAsync(CancellationToken iptal)
    {
        IReadOnlyList<Bilet> aktifler = await biletler.AktifBiletleriListeleAsync(subeKodu: _aktifSubeKodu, iptal: iptal);
        if (aktifler.Count == 0)
        {
            Console.WriteLine("Bu şubede aktif araç yok.");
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

    private async Task OdemeIadesiYapAsync(CancellationToken iptal)
    {
        string? makbuzNo = ZorunluMetinOku(
            "İade edilecek makbuz numarası (örn. MKB-20261215-XXXXXXXX): ",
            "Makbuz numarası boş olamaz.");
        if (makbuzNo is null)
            return;

        Sonuc<Odeme> sonuc = await odemeler.IadeYapAsync(makbuzNo, iptal);
        SonucYazdir(
            sonuc,
            o => $"İade tamamlandı | Makbuz: {o.MakbuzNo} | Plaka: {o.Plaka} | Tutar: {o.Tutar:F2} TL",
            "İade yapılamadı");
    }

    private async Task OdemeYontemiRaporuGosterAsync(CancellationToken iptal)
    {
        DateOnly bugun = DateOnly.FromDateTime(saat.GetUtcNow().UtcDateTime);
        IReadOnlyList<OdemeYontemiOzeti> ozetler = await odemeler.OdemeYontemineGoreOzetGetirAsync(bugun, iptal);

        if (ozetler.Count == 0)
        {
            Console.WriteLine($"{bugun:dd.MM.yyyy} tarihinde tamamlanmış ödeme kaydı yok.");
            return;
        }

        Console.WriteLine($"Ödeme Yöntemi Raporu ({bugun:dd.MM.yyyy}):");
        foreach (OdemeYontemiOzeti ozet in ozetler)
        {
            Console.WriteLine($"  - {ozet.Yontem}: {ozet.IslemAdedi} işlem, {ozet.ToplamTutar:F2} TL");
        }
    }

    private async Task DenetimGunluguGosterAsync(CancellationToken iptal)
    {
        IReadOnlyList<DenetimKaydi> sonKayitlar = await denetimler.SonKayitlariGetirAsync(adet: 15, iptal: iptal);
        if (sonKayitlar.Count == 0)
        {
            Console.WriteLine("Henüz işlenmiş denetim kaydı bulunmuyor.");
            return;
        }

        IReadOnlyList<DenetimOlayOzeti> ozetler = await denetimler.OlayTipineGoreOzetGetirAsync(iptal);
        Console.WriteLine("Olay Özeti: " + string.Join(" | ", ozetler.Select(o => $"{o.OlayTipi}: {o.KayitAdedi}")));

        foreach (DenetimKaydi k in sonKayitlar)
        {
            string plakaBilgisi = k.Plaka is null ? "-" : k.Plaka;
            Console.WriteLine(
                $"  [{k.Zaman.ToLocalTime():dd.MM.yyyy HH:mm:ss}] {k.OlayTipi} | {k.SubeKodu} | {plakaBilgisi} | {k.Aciklama}");
        }
    }

    private async Task AnlikUcretSorgulaAsync(CancellationToken iptal)
    {
        string? plaka = ZorunluMetinOku("Sorgulanacak araç plakası: ", "Plaka boş olamaz.");
        if (plaka is null)
            return;

        Sonuc<AnlikUcretOzeti> sonuc = await biletler.AnlikUcretSorgulaAsync(plaka, iptal);
        SonucYazdir(
            sonuc,
            o => $"Plaka: {o.Plaka} ({o.AracTipi}) | Şube: {o.SubeKodu} | Süre: {o.GecenDakika:F1} dk | Anlık Tahmini Ücret: {o.TahminiUcret:F2} TL" +
                 (o.AktifAbonelikPlani is { } plan ? $" | Abonelik: {plan} (%{o.AbonelikIndirimOrani * 100m:F0} indirim)" : string.Empty),
            "Sorgulanamadı");
    }

    private async Task AbonelikOlusturAsync(CancellationToken iptal)
    {
        string? plaka = ZorunluMetinOku("Abone araç plakası: ", "Plaka boş olamaz.");
        if (plaka is null)
            return;

        string? musteri = ZorunluMetinOku("Müşteri adı soyadı: ", "Müşteri adı boş olamaz.");
        if (musteri is null)
            return;

        AbonelikPlani? plan = EnumSec<AbonelikPlani>(
            "Abonelik planı: 1) Aylık (%50 indirim)  2) Yıllık (%75 indirim)  3) VIP (%100 ücretsiz)",
            "Plan seçimi: ",
            "Geçersiz abonelik planı.");
        if (plan is null)
            return;

        Sonuc<Abonelik> sonuc = await abonelikler.AbonelikOlusturAsync(
            plaka: plaka,
            musteriAdi: musteri,
            plan: plan.Value,
            iptal: iptal);

        SonucYazdir(
            sonuc,
            a => $"Abonelik tanımlandı | Plaka: {a.Plaka} | Müşteri: {a.MusteriAdi} | Plan: {a.Plan} (%{a.IndirimOrani * 100m:F0}) | Bitiş: {a.BitisTarihi.ToLocalTime():dd.MM.yyyy}",
            "Abonelik tanımlanamadı");
    }

    private async Task AbonelikIptalEtAsync(CancellationToken iptal)
    {
        string? plaka = ZorunluMetinOku("İptal edilecek abone plakası: ", "Plaka boş olamaz.");
        if (plaka is null)
            return;

        Sonuc<Abonelik> sonuc = await abonelikler.AbonelikIptalEtAsync(plaka, iptal);
        SonucYazdir(
            sonuc,
            a => $"Abonelik iptal edildi | Plaka: {a.Plaka} ({a.Plan})",
            "İptal yapılamadı");
    }

    private async Task AbonelikleriListeleAsync(CancellationToken iptal)
    {
        IReadOnlyList<Abonelik> aktifler = await abonelikler.AktifAbonelikleriListeleAsync(iptal);
        if (aktifler.Count == 0)
        {
            Console.WriteLine("Aktif abonelik bulunmuyor.");
            return;
        }

        IReadOnlyList<AbonelikPlanOzeti> ozetler = await abonelikler.PlanBazliOzetGetirAsync(iptal);
        Console.WriteLine("Plan Özeti: " + string.Join(" | ", ozetler.Select(o => $"{o.Plan}: {o.AktifAdet}")));

        foreach (Abonelik a in aktifler)
        {
            Console.WriteLine(
                $"  {a.Plaka} | {a.MusteriAdi} | {a.Plan} (%{a.IndirimOrani * 100m:F0}) | Bitiş: {a.BitisTarihi.ToLocalTime():dd.MM.yyyy}");
        }
    }

    private static string? ZorunluMetinOku(string istem, string bosHataMesaji)
    {
        Console.Write(istem);
        string? girdi = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(girdi))
        {
            Console.WriteLine(bosHataMesaji);
            return null;
        }

        return girdi.Trim();
    }

    private static TEnum? EnumSec<TEnum>(
        string secenekSatiri,
        string istem,
        string gecersizMesaji,
        Func<TEnum, bool>? ekKosul = null)
        where TEnum : struct, Enum
    {
        Console.WriteLine(secenekSatiri);
        Console.Write(istem);
        string? girdi = Console.ReadLine();

        if (!int.TryParse(girdi, out int sayisalDeger))
        {
            Console.WriteLine(gecersizMesaji);
            return null;
        }

        TEnum secilen = (TEnum)Enum.ToObject(typeof(TEnum), sayisalDeger);
        if (!Enum.IsDefined(secilen) || (ekKosul is not null && !ekKosul(secilen)))
        {
            Console.WriteLine(gecersizMesaji);
            return null;
        }

        return secilen;
    }

    private static void SonucYazdir<T>(
        Sonuc<T> sonuc,
        Func<T, string> basariliBicim,
        string hataOnEki)
    {
        string mesaj = sonuc switch
        {
            Basarili<T>(var deger) => basariliBicim(deger),
            Hatali<T>(var neden) => $"{hataOnEki}: {neden}",
            _ => throw new InvalidOperationException("Beklenmeyen sonuç türü."),
        };

        Console.WriteLine(mesaj);
    }
}
