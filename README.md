# Otopark Yönetim Sistemi

![Testler](https://github.com/Lawlace/otopark-yonetimi/actions/workflows/test.yml/badge.svg)

Küçük tek alanlı otoparklardan çok katlı ve çok şubeli kurumsal işletmelere kadar aynı kod tabanıyla ölçeklenebilen (**Zero-Swap Scalability**), hiyerarşik veri modeli (`Şube → Bölge/Kat → Park Yeri`) ve özellik bayrakları (`appsettings.json`) üzerine kurulu katmanlı C# konsol uygulaması.

**Geliştiren:** Uğur Doğan

İleri Programlama I (C# · .NET 10) dersinin dönem projesi olarak geliştirildi.

---

## Temel Yetenekler

- **Hiyerarşik Kapasite ve Uyumluluk Yönetimi:** `Standart`, `Engelli`, `Elektrikli` ve `Vip` park yerleri ile `Otomobil`, `Suv`, `Motosiklet`, `Engelli` ve `Elektrikli` araç tipleri arasında öncelikli otomatik yer tahsisi.
- **Bilet, Ödeme, İade ve Kayıp Bilet Yaşam Döngüsü:** Mükerrer plaka giriş engeli, `SemaphoreSlim` ile eşzamanlı çifte tahsis (*race condition*) koruması, Strategy Pattern (`IUcretStratejisi`) tabanlı hafta sonu ve günlük tavan tarifesi, ücretsiz çıkış süresi (*grace period*), plaka ile anlık tahmini ücret sorgulama, kayıp bilet tavan ücreti, makbuz üretimi (`MKB-yyyyMMdd-...`) ve makbuz numarasıyla iade.
- **Özellik Bayrakları (`Feature Flags`):** `CokluSubeAktif` ve `AbonelikAktif` ayarlarıyla küçük işletmede sade tek şube menüsü, kurumsal modda çoklu şube geçişi ve `Aylik` (%50), `Yillik` (%75), `Vip` (%100) abonelik yönetimi.
- **Anlık Kapasite Uyarısı (`event`):** Şube doluluk oranı yapılandırılan eşiği (`DolulukUyariYuzdesi`) aştığında `KapasiteDoldu` olayıyla operatöre anlık konsol bildirimi.
- **`Channel<T>` Toplu (Batch) Arka Plan Denetim Günlüğü:** Giriş, çıkış, ödeme, iade, abonelik ve kapasite uyarılarının ana akışı bloklamadan sınırlı kapasiteli (`BoundedChannel`) kuyruk üzerinden toplu paketler (*batching*) halinde arka planda kalıcı depoya işlenmesi ve kapanışta kuyruk boşaltma (*graceful drain*) garantisi.

---

## Mimari ve Bağımlılık Akışı

Bağımlılıklar dış katmanlardan (`Uygulama`, `Altyapi`) iç katmana (`Cekirdek`) doğru akar; `Cekirdek` dosya sistemine veya konsola bağımlı değildir.

```mermaid
flowchart LR
    subgraph Uygulama["src/Uygulama (Konsol & Host)"]
        Menu["Menu (Konsol UI)"]
        Worker["DenetimArkaPlanServisi (BackgroundService)"]
    end

    subgraph Cekirdek["src/Cekirdek (İş Kuralları & Modeller)"]
        Servisler["ParkYeri / Bilet / Ucretlendirme / Odeme / Abonelik Servisleri"]
        Kanal["IDenetimKuyrugu (DenetimKanali - Channel&lt;DenetimKaydi&gt;)"]
        Denetim["DenetimServisi"]
        DepoArayuz["IDepo&lt;T&gt; & Sonuc&lt;T&gt;"]
    end

    subgraph Altyapi["src/Altyapi (Kalıcılık)"]
        JsonDepo["JsonDepo&lt;T&gt; (veri/*.json)"]
    end

    Menu --> Servisler
    Menu --> Denetim
    Servisler --> Kanal
    Servisler --> DepoArayuz
    Worker --> Denetim
    Denetim --> Kanal
    Denetim --> DepoArayuz
    JsonDepo -. "gerçekleştirir" .-> DepoArayuz
```

| Proje | Sorumluluk |
| ----- | ---------- |
| `src/Cekirdek` | Alan kayıtları (`ParkYeri`, `Bilet`, `Odeme`, `Abonelik`, `DenetimKaydi`, `CikisMakbuzu`, `AnlikUcretOzeti` ve rapor özetleri), ayarlar (`OtoparkAyarlari`), ortak doğrulama (`PlakaYardimcisi`), `IDepo<T>`, `IUcretStratejisi`, `IDenetimKuyrugu`, `Sonuc<T>` ve servisler (`ParkYeriServisi`, `BiletServisi`, `StandartTarifeStratejisi`, `UcretlendirmeServisi`, `OdemeServisi`, `AbonelikServisi`, `DenetimKanali`, `DenetimServisi`) |
| `src/Altyapi` | Eşzamanlı dosya erişim kilitli jenerik JSON dosya deposu (`JsonDepo<T>`) ve depo klasör ayarları (`DepoAyarlari`) |
| `src/Uygulama` | Özellik bayrağı duyarlı konsol menüsü (`Menu`, `KapasiteDoldu` olay aboneliği), arka plan kanal tüketicisi (`DenetimArkaPlanServisi`), Generic Host DI kayıtları (`Program.cs`) ve `appsettings.json` |
| `tests/Testler` | Dosya sistemine dokunmayan bellek içi sahte nesneler (`SahteDepo<T>`, `SahteSaat`) ile yazılmış 82 xUnit birim, eşzamanlılık ve entegrasyon testi |

---

## Kullanılan C# ve .NET Mekanizmaları

| Mekanizma | Uygulamadaki Karşılığı | Konum |
| --------- | ---------------------- | ----- |
| `record` | Değişmez (immutable) varlıklar ve `with` ile durum geçişleri (`ParkYeri`, `Bilet`, `Odeme`, `Abonelik`, `DenetimKaydi`) | `src/Cekirdek/Modeller/` |
| Jenerikler (`IDepo<T>`) | 5 farklı kayıt tipinin (`ParkYeri`, `Bilet`, `Odeme`, `Abonelik`, `DenetimKaydi`) aynı jenerik depo soyutlamasıyla saklanması | `IDepo.cs`, `JsonDepo.cs`, `SahteDepo.cs` |
| Olay (`event`) | Doluluk eşiği aşıldığında tetiklenen `EventHandler<KapasiteDolduOlayi>` ve konsol menüsü aboneliği | `BiletServisi.cs`, `Menu.cs` |
| LINQ Raporları | Doluluk/tip dağılımı, günlük ciro ve ortalama kalış süresi, ödeme yöntemi özeti, abonelik plan özeti ve denetim olay dağılımı | `ParkYeriServisi`, `BiletServisi`, `OdemeServisi`, `AbonelikServisi`, `DenetimServisi` |
| Desen Eşleme | İlişkisel (`<= 1`, `<= 4`, `<= 12`), demet (`(aracTipi, yerTipi)`) ve sonuç tipi (`Basarili<T>` / `Hatali<T>`) `switch` ifadeleri | `UcretlendirmeServisi.cs`, `ParkYeriServisi.cs`, `Menu.cs` |
| Hata Yönetimi | Koruma cümleleri (`ArgumentException` / `ArgumentOutOfRangeException`), geçersiz durum (`InvalidOperationException`) ve olağan iş sonucu (`Sonuc<T>`) ayrımı | Tüm çekirdek servisler |
| DI, Yapılandırma, Günlükleme | Kurucu enjeksiyonu (`ValidateOnBuild`), `IOptions<OtoparkAyarlari>`, `ILogger<T>` ve deterministik `TimeProvider` | `Program.cs`, `OtoparkAyarlari.cs` |
| `async` / `await` & `CancellationToken` | Tüm depo ve servis çağrılarında uçtan uca `CancellationToken` iletimi ve `Ctrl+C` zarif kapanış desteği | Tüm servisler ve `Program.cs` |
| `Channel<T>` & `BackgroundService` | Çoklu üretici–tek tüketici sınırlı kapasiteli (`BoundedChannel`) asenkron denetim kuyruğu ve kapanışta tam boşaltma | `DenetimKanali.cs`, `DenetimServisi.cs`, `DenetimArkaPlanServisi.cs` |

### Hata Yönetimi Yaklaşımı

- **Geçersiz argümanlar** (boş plaka/yer numarası/müşteri adı, negatif tutar, `[0..1]` dışı indirim oranı, tanımsız `enum` değeri, çıkış zamanının girişten önce olması) servis sınırında koruma cümleleriyle (`ArgumentException`, `ArgumentOutOfRangeException`) reddedilir.
- **Geçersiz nesne durumu** (kapatılmış `DenetimKanali` kuyruğuna yeni kayıt yazma girişimi) `InvalidOperationException` fırlatır.
- **Olağan iş başarısızlıkları** (devre dışı özellik bayrağı, mükerrer plaka/park yeri/abonelik, uygun boş yer kalmaması, abonesiz aracın abonelik ödemesi seçmesi, bulunamayan veya iade edilmiş makbuz) istisna fırlatmak yerine `Sonuc<T>` (`Basarili<T>` / `Hatali<T>`) döndürür.

---

## Çalıştırma ve Yapılandırma

**.NET 10 SDK** gerekir (`dotnet --version`).

Küçük işletme (varsayılan tek şube modu):

```bash
dotnet run --project src/Uygulama
```

Kurumsal mod (çoklu şube ve abonelik/VIP modülleri açık):

```bash
dotnet run --project src/Uygulama -- --Otopark:CokluSubeAktif=true --Otopark:AbonelikAktif=true
```

Testleri çalıştırma:

```bash
dotnet test
```

### `appsettings.json` Ayarları (`Otopark` Bölümü)

| Anahtar | Varsayılan | Açıklama |
| ------- | ---------- | -------- |
| `VarsayilanSubeKodu` | `"SUBE-01"` | Tek şube modunda ve başlangıçta kullanılan şube kodu |
| `VarsayilanBolgeAdi` | `"Zemin Kat"` | Varsayılan bölge / kat adı |
| `SaatlikUcret` | `50` | Standart otomobil baz saatlik ücreti (TL) |
| `UcretsizDakika` | `15` | Ücretsiz çıkış süresi (dakika) |
| `KayipBiletUcreti` | `500` | Kayıp bilet durumunda uygulanan asgari tavan ücret (TL) |
| `HaftaSonuCarpani` | `1.25` | Cumartesi ve Pazar günleri uygulanan tarife çarpanı |
| `GunlukTavanUcret` | `400` | 24 saatlik dilim başına uygulanan azami ücret tavanı (TL) |
| `DolulukUyariYuzdesi` | `90` | `KapasiteDoldu` olayının tetikleneceği doluluk yüzdesi |
| `CokluSubeAktif` | `false` | Çoklu şube ve bölge/kat seçimini etkinleştirir |
| `AbonelikAktif` | `false` | Aylık, yıllık ve VIP abonelik yönetimini etkinleştirir |

---

## Örnek Kullanım

```text
=== Otopark Yönetim Sistemi [Şube: SUBE-02] ===
1) Varsayılan otoparkı hazırla (10 park yeri)
2) Yeni park yeri ekle
3) Doluluk durumunu görüntüle
4) Tüm park yerlerini listele
5) Araç girişi yap (Check-In)
6) Araç çıkışı yap (Check-Out / Kayıp Bilet)
7) Aktif biletleri listele
8) Günlük ciro raporu
9) Ödeme iadesi yap (Makbuz No)
10) Ödeme yöntemine göre günlük rapor
11) Denetim günlüğünü görüntüle (Son kayıtlar)
12) Aktif şube değiştir
13) Yeni abonelik tanımla (Aylık / Yıllık / VIP)
14) Abonelik iptal et
15) Aktif abonelikleri ve plan özetini listele
0) Çıkış

Seçiminiz: 13
Abone araç plakası: 03 VIP 01
Müşteri adı soyadı: Ali Yilmaz
Abonelik planı: 1) Aylık (%50 indirim)  2) Yıllık (%75 indirim)  3) VIP (%100 ücretsiz)
Plan seçimi: 3
Abonelik tanımlandı | Plaka: 03 VIP 01 | Müşteri: Ali Yilmaz | Plan: Vip (%100) | Bitiş: 24.12.2027

Seçiminiz: 5
Plaka (örn. 03 ABC 123): 03 VIP 01
Araç tipi: 1) Otomobil  2) SUV  3) Motosiklet  4) Engelli  5) Elektrikli
Tip seçimi: 1
[UYARI] SUBE-02 şubesinde doluluk %100.0 (1/1) - %90 eşiği aşıldı!
Giriş onaylandı | Bilet: 4fd5fd10 | Şube: SUBE-02 | Plaka: 03 VIP 01 | Giriş: 14:15

Seçiminiz: 6
Çıkış yapacak araç plakası: 03 VIP 01
Ödeme yöntemi: 1) Nakit  2) Kredi Kartı  3) HGS/OGS  4) Abonelik
Yöntem seçimi: 4
Kayıp bilet mi? (E/H): H
Çıkış tamamlandı | Plaka: 03 VIP 01 | Tutar: 0.00 TL | Yöntem: Abonelik | Makbuz: MKB-20261228-3705BD19 [ABONELİK İNDİRİMİ: %100]

Seçiminiz: 11
Olay Özeti: AracGirisi: 1 | AracCikisi: 1 | OdemeAlindi: 1 | AbonelikOlusturuldu: 1 | KapasiteUyarisi: 1
  [28.12.2026 14:15:12] AracCikisi | SUBE-02 | 03 VIP 01 | Çıkış: 0.00 TL | Makbuz: MKB-20261228-3705BD19
  [28.12.2026 14:15:12] OdemeAlindi | MERKEZ | 03 VIP 01 | Makbuz: MKB-20261228-3705BD19 | 0.00 TL (Abonelik)
  [28.12.2026 14:15:05] KapasiteUyarisi | SUBE-02 | - | Doluluk %100.0 (1/1)
  [28.12.2026 14:15:05] AracGirisi | SUBE-02 | 03 VIP 01 | Giriş: 1. Kat/A-01 (Otomobil)
  [28.12.2026 14:14:58] AbonelikOlusturuldu | SUBE-01 | 03 VIP 01 | Plan: Vip (%100) | Müşteri: Ali Yilmaz
```

---

## Yapay Zekâ Kullanımı

Bu projede yapay zekâ araçlarını nasıl kullandığım, hangi önerileri kabul edip hangilerini düzelttiğim veya reddettiğim [`YAPAY-ZEKA.md`](YAPAY-ZEKA.md) dosyasında adım adım belgelenmiştir.
