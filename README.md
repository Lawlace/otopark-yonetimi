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

## Mimari

| Proje | Sorumluluk |
| ----- | ---------- |
| `src/Cekirdek` | Alan kayıtları (`ParkYeri`, `Bilet`, `DolulukOzeti`, `GunlukCiroOzeti`, `KapasiteDolduOlayi`), ayarlar (`OtoparkAyarlari`), `IDepo<T>`, `Sonuc<T>` ve iş kuralı servisleri (`ParkYeriServisi`, `BiletServisi`, `UcretlendirmeServisi`) |
| `src/Altyapi` | JSON dosya deposu (`JsonDepo<T>`) ve depo ayarları (`DepoAyarlari`) |
| `src/Uygulama` | Konsol menüsü (`Menu`, `KapasiteDoldu` olay aboneliği), DI kayıtları (`Program.cs`) ve `appsettings.json` |
| `tests/Testler` | xUnit testleri (`SahteDepo<T>`, `SahteSaat`, `ParkYeriServisiTestleri`, `UcretlendirmeServisiTestleri`, `BiletServisiTestleri`, `SonucTestleri`, `JsonDepoTestleri`) |

### Hata Yönetimi Yaklaşımı

- **Geçersiz argümanlar** (boş park yeri numarası, tanımsız enum değeri) servis girişinde koruma cümleleriyle (`ArgumentException`, `ArgumentOutOfRangeException`) yakalanır.
- **Olağan iş başarısızlıkları** (mükerrer park yeri, uygun boş yer bulunamaması, zaten başlatılmış varsayılan otopark) istisna yerine `Sonuc<T>` (`Basarili<T>` / `Hatali<T>`) ile döndürülür ve menüde desen eşleme ile kullanıcıya gösterilir.

## Yapay zekâ kullanımı

Bu projede yapay zekâ araçlarını nasıl kullandığım [`YAPAY-ZEKA.md`](YAPAY-ZEKA.md) dosyasında belgelenmiştir.
