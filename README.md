# Otopark Yönetim Sistemi

![Testler](https://github.com/Lawlace/otopark-yonetimi/actions/workflows/test.yml/badge.svg)

Küçük, orta ve büyük ölçekli işletmeler için hiyerarşik veri modeli (`Şube → Bölge → Park Yeri`) ve yapılandırılabilir ayarlar (`appsettings.json`) üzerine kurulu, katmanlı C# konsol tabanlı otopark yönetim uygulaması.

**Geliştiren:** Uğur Doğan

İleri Programlama I (C# · .NET 10) dersinin dönem projesi olarak geliştirildi.

## Çalıştırma

.NET 10 SDK gerekir (`dotnet --version`).

```bash
dotnet run --project src/Uygulama
```

Testler:

```bash
dotnet test
```

## Örnek kullanım

```text
=== Otopark Yönetim Sistemi ===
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
0) Çıkış
Seçiminiz: 1
Varsayılan otopark 10 park yeri ile hazırlandı.

Seçiminiz: 5
Plaka (örn. 03 ABC 123): 03 ABC 123
Araç tipi: 1) Otomobil  2) SUV  3) Motosiklet  4) Engelli  5) Elektrikli
Tip seçimi: 1
Giriş onaylandı | Bilet: 9800ffed | Plaka: 03 ABC 123 | Giriş: 11:16

Seçiminiz: 6
Çıkış yapacak araç plakası: 03 ABC 123
Ödeme yöntemi: 1) Nakit  2) Kredi Kartı  3) HGS/OGS  4) Abonelik
Yöntem seçimi: 2
Kayıp bilet mi? (E/H): E
Çıkış tamamlandı | Plaka: 03 ABC 123 | Tutar: 500.00 TL | Yöntem: KrediKarti | Makbuz: MKB-20261215-897D0B0E [KAYIP BİLET]

Seçiminiz: 10
Ödeme Yöntemi Raporu (15.12.2026):
  - KrediKarti: 1 işlem, 500.00 TL
```

## Mimari

| Proje | Sorumluluk |
| ----- | ---------- |
| `src/Cekirdek` | Alan kayıtları (`ParkYeri`, `Bilet`, `Odeme`, `CikisMakbuzu`, `DolulukOzeti`, `GunlukCiroOzeti`, `OdemeYontemiOzeti`, `KapasiteDolduOlayi`), ayarlar (`OtoparkAyarlari`), `IDepo<T>`, `Sonuc<T>` ve iş kuralı servisleri (`ParkYeriServisi`, `BiletServisi`, `UcretlendirmeServisi`, `OdemeServisi`) |
| `src/Altyapi` | JSON dosya deposu (`JsonDepo<T>`) ve depo ayarları (`DepoAyarlari`) |
| `src/Uygulama` | Konsol menüsü (`Menu`, `KapasiteDoldu` olay aboneliği), DI kayıtları (`Program.cs`) ve `appsettings.json` |
| `tests/Testler` | xUnit testleri (`SahteDepo<T>`, `SahteSaat`, `ParkYeriServisiTestleri`, `UcretlendirmeServisiTestleri`, `BiletServisiTestleri`, `OdemeServisiTestleri`, `SonucTestleri`, `JsonDepoTestleri`) |

### Hata Yönetimi Yaklaşımı

- **Geçersiz argümanlar** (boş plaka/yer numarası, negatif tutar, tanımsız enum değeri, çıkışın girişten önce olması) servis girişinde koruma cümleleriyle (`ArgumentException`, `ArgumentOutOfRangeException`) yakalanır.
- **Olağan iş başarısızlıkları** (mükerrer park yeri/plaka, uygun boş yer bulunamaması, aktif bileti olmayan plaka çıkışı, bulunamayan veya zaten iade edilmiş makbuz) istisna yerine `Sonuc<T>` (`Basarili<T>` / `Hatali<T>`) ile döndürülür ve menüde desen eşleme ile kullanıcıya gösterilir.

## Yapay zekâ kullanımı

Bu projede yapay zekâ araçlarını nasıl kullandığım [`YAPAY-ZEKA.md`](YAPAY-ZEKA.md) dosyasında belgelenmiştir.
