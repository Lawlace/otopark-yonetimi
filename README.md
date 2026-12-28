# Otopark Yönetim Sistemi

![Testler](https://github.com/Lawlace/otopark-yonetimi/actions/workflows/test.yml/badge.svg)

Küçük, orta ve büyük ölçekli işletmeler için hiyerarşik veri modeli (`Şube → Bölge → Park Yeri`) ve özellik bayrakları (`appsettings.json` üzerinden `CokluSubeAktif`, `AbonelikAktif`) üzerine kurulu, katmanlı C# konsol tabanlı otopark yönetim uygulaması.

**Geliştiren:** Uğur Doğan

İleri Programlama I (C# · .NET 10) dersinin dönem projesi olarak geliştirildi.

## Çalıştırma

.NET 10 SDK gerekir (`dotnet --version`).

Küçük işletme (varsayılan tek şube modu):

```bash
dotnet run --project src/Uygulama
```

Kurumsal mod (çoklu şube ve abonelik/VIP modülleri açık):

```bash
dotnet run --project src/Uygulama -- --Otopark:CokluSubeAktif=true --Otopark:AbonelikAktif=true
```

Testler:

```bash
dotnet test
```

## Örnek kullanım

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
Giriş onaylandı | Bilet: 4fd5fd10 | Şube: SUBE-02 | Plaka: 03 VIP 01 | Giriş: 03:38

Seçiminiz: 6
Çıkış yapacak araç plakası: 03 VIP 01
Ödeme yöntemi: 1) Nakit  2) Kredi Kartı  3) HGS/OGS  4) Abonelik
Yöntem seçimi: 4
Kayıp bilet mi? (E/H): H
Çıkış tamamlandı | Plaka: 03 VIP 01 | Tutar: 0.00 TL | Yöntem: Abonelik | Makbuz: MKB-20261224-3705BD19 [ABONELİK İNDİRİMİ: %100]
```

## Mimari

| Proje | Sorumluluk |
| ----- | ---------- |
| `src/Cekirdek` | Alan kayıtları (`ParkYeri`, `Bilet`, `Odeme`, `Abonelik`, `DenetimKaydi`, `CikisMakbuzu`, `DolulukOzeti`, `GunlukCiroOzeti`, `OdemeYontemiOzeti`, `AbonelikPlanOzeti`, `DenetimOlayOzeti`, `KapasiteDolduOlayi`), ayarlar (`OtoparkAyarlari`), `IDepo<T>`, `IDenetimKuyrugu`, `Sonuc<T>` ve servisler (`ParkYeriServisi`, `BiletServisi`, `UcretlendirmeServisi`, `OdemeServisi`, `AbonelikServisi`, `DenetimKanali`, `DenetimServisi`) |
| `src/Altyapi` | JSON dosya deposu (`JsonDepo<T>`) ve depo ayarları (`DepoAyarlari`) |
| `src/Uygulama` | Özellik bayrağı duyarlı konsol menüsü (`Menu`, `KapasiteDoldu` aboneliği), `Channel<T>` arka plan tüketicisi (`DenetimArkaPlanServisi`), DI kayıtları (`Program.cs`) ve `appsettings.json` |
| `tests/Testler` | xUnit testleri (`SahteDepo<T>`, `SahteSaat`, `ParkYeriServisiTestleri`, `UcretlendirmeServisiTestleri`, `BiletServisiTestleri`, `OdemeServisiTestleri`, `AbonelikServisiTestleri`, `DenetimServisiTestleri`, `SonucTestleri`, `JsonDepoTestleri`) |

### Hata Yönetimi Yaklaşımı

- **Geçersiz argümanlar** (boş plaka/yer numarası/müşteri adı, negatif tutar, `[0..1]` dışı indirim oranı, tanımsız enum değeri, çıkışın girişten önce olması) servis girişinde koruma cümleleriyle (`ArgumentException`, `ArgumentOutOfRangeException`) yakalanır.
- **Geçersiz nesne durumu** (kapatılmış `DenetimKanali` kuyruğuna yeni kayıt yazma denemesi) `InvalidOperationException` ile reddedilir.
- **Olağan iş başarısızlıkları** (devre dışı özellik bayrağı, mükerrer park yeri/plaka/abonelik, uygun boş yer bulunamaması, abonesiz aracın abonelikle çıkış denemesi, bulunamayan veya zaten iade edilmiş makbuz) istisna yerine `Sonuc<T>` (`Basarili<T>` / `Hatali<T>`) ile döndürülür ve menüde desen eşleme ile kullanıcıya gösterilir.

## Yapay zekâ kullanımı

Bu projede yapay zekâ araçlarını nasıl kullandığım [`YAPAY-ZEKA.md`](YAPAY-ZEKA.md) dosyasında belgelenmiştir.
