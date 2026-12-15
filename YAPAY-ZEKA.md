# Yapay Zekâ Kullanım Günlüğü

Bu projede yapay zekâ araçlarını kullanmanız serbesttir. Bu dosya, onları
**nasıl** kullandığınızı gösterir: ne istediniz, ne aldınız, neyi kabul
ettiniz, neyi düzelttiniz ya da reddettiniz ve doğru olduğundan nasıl emin
oldunuz.

| Tarih | Araç | Ne istedim | Ne aldım | Ne yaptım: kabul / düzelttim / reddettim, neden | Nasıl doğruladım |
| ----- | ---- | ---------- | -------- | ----------------------------------------------- | ---------------- |
| 10.12 | Antigravity | Mimari tasarım dokümanına ve SD329 şablonuna uygun çekirdek otopark modelleri (`ParkYeri`, `Bilet`, `OtoparkAyarlari`) ve `ParkYeriServisi` tasarımı | İlk öneride 5 ayrı İngilizce proje ve doğrudan PostgreSQL bağlantısı önerildi; ardından SD329 şablonunun 4 projesine (`Cekirdek`, `Altyapi`, `Uygulama`, `Testler`) ve `IDepo<T>` / `Sonuc<T>` yapısına uygun servis ve kayıtlar oluşturuldu | Şablon proje adlarını değiştirme önerisini **reddettim** (kılavuz proje adlarının korunmasını istiyor); `ParkYeriServisi` içindeki desen eşleme (`switch`), `OtoparkAyarlari` (`IOptions`), `ILogger` ve `CancellationToken` yapısını **kabul ettim** | `dotnet build` (0 uyarı, 0 hata) ve `dotnet test` (13/13 test geçti) |
| 10.12 | Antigravity | `ParkYeriServisi` için dosya sistemine yazmayan birim testleri (`SahteDepo<T>` ve `ParkYeriServisiTestleri`) | Bellekte çalışan `SahteDepo<T>` ve boş, mükerrer, geçersiz girdi, araç-yer uyumluluk önceliği ve doluluk hesaplama testleri | Testlerin `JsonDepo` yerine bellekteki sahte depo ile çalışmasını **kabul ettim**; `[Theory]` ile boş/boşluklu plaka/yer numarası sınır durumlarını kapsadığını kontrol ettim | `dotnet test --no-build --nologo` çıktısında 8 yeni test senaryosu dahil toplam 13 test yeşil geçti |
| 10.12 | Antigravity | Araç giriş-çıkış (`BiletServisi`), ilişkisel desen eşlemeli ücretlendirme (`UcretlendirmeServisi`), `KapasiteDoldu` olayı ve günlük ciro LINQ raporu | `IDepo<Bilet>` ve `IDepo<ParkYeri>` kullanan `BiletServisi`, `TimeProvider` ile deterministik zaman yönetimi, `KapasiteDoldu` olayı ve menü aboneliği, `switch` ilişkisel desen eşlemeli `UcretlendirmeServisi` | Zaman bağımlılığını `DateTimeOffset.Now` yerine `TimeProvider` üzerinden enjekte etmeyi **kabul ettim**; böylece testlerde `Thread.Sleep` kullanmadan süre sınırlarını (`15 dk` vs `16 dk`) deterministik sınayabildim | `dotnet build` (0 uyarı, 0 hata) ve `dotnet test` (32/32 test geçti) |
| 14.12 | Antigravity | Ödeme ve kayıp bilet özelliğinin 1. parçası: `Odeme` modelleri, `OdemeServisi` (ödeme, iade, yöntem bazlı LINQ özeti) ve birim testleri | `OdemeYontemi`, `OdemeDurumu`, `Odeme`, `OdemeYontemiOzeti` kayıtları, `IDepo<Odeme>` kullanan `OdemeServisi` ve `OdemeServisiTestleri` | Ödeme/iade iş kurallarını `BiletServisi`'ne gömmek yerine ayrı bir `OdemeServisi` olarak ayırmayı **kabul ettim**; aynı bilete ikinci ödeme alınmasını ve zaten iade edilmiş makbuzun tekrar iade edilmesini `Sonuc<T>` ile engelledim | `dotnet build` (0 uyarı, 0 hata) ve `dotnet test` (38/38 test geçti) |
| 15.12 | Antigravity | Ödeme ve kayıp bilet 2. parça: `KayipBiletUcreti` ayarı, `UcretlendirmeServisi` kayıp bilet kuralı ve `BiletServisi`–`OdemeServisi` çıkış entegrasyonu (`CikisMakbuzu`) | `OtoparkAyarlari.KayipBiletUcreti`, `Bilet.KayipBiletMi`, `CikisMakbuzu` kaydı, `UcretlendirmeServisi` tavan kuralı ve `BiletServisi.CikisYapAsync` ödeme entegrasyonu + testler | Kayıp bilette yalnızca sabit ücret almak yerine `Math.Max(normalTutar, KayipBiletUcreti)` kuralını **kabul ettim**; ayrıca ödeme başarısızsa bilet kapanmadan ve park yeri boşaltılmadan erken dönülmesini doğruladım | `dotnet build` (0 uyarı, 0 hata) ve `dotnet test` (42/42 test geçti) |

## Değişiklik isteği

Son teslimden sonra reponuza bir **issue** açılacak ve sizden bir değişiklik
istenecek. O değişikliği yaparken kullandığınız yapay zekâ adımlarını da bu
tabloya ekleyin ve pull request açıklamasında bu bölüme bağlantı verin.
