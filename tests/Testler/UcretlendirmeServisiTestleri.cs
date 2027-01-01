using Cekirdek;
using Cekirdek.Modeller;
using Cekirdek.Servisler;
using Microsoft.Extensions.Options;

namespace Testler;

public class UcretlendirmeServisiTestleri
{
    private static UcretlendirmeServisi ServisOlustur(decimal saatlikUcret = 50m, int ucretsizDakika = 15) =>
        new(Options.Create(new OtoparkAyarlari
        {
            SaatlikUcret = saatlikUcret,
            UcretsizDakika = ucretsizDakika,
        }));

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(15)]
    public void Ucretsiz_sure_siniri_icindeki_cikislarda_ucret_sifirdir(int dakika)
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 50m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

        decimal ucret = servis.Hesapla(giris, giris.AddMinutes(dakika), AracTipi.Otomobil);

        Assert.Equal(0m, ucret);
    }

    [Fact]
    public void Ucretsiz_sure_bir_dakika_asildiginda_bir_saatlik_ucret_hesaplanir()
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 50m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

        decimal ucret = servis.Hesapla(giris, giris.AddMinutes(16), AracTipi.Otomobil);

        Assert.Equal(50m, ucret);
    }

    [Theory]
    [InlineData(AracTipi.Motosiklet, 30.00)]
    [InlineData(AracTipi.Engelli, 25.00)]
    [InlineData(AracTipi.Otomobil, 50.00)]
    [InlineData(AracTipi.Elektrikli, 55.00)]
    [InlineData(AracTipi.Suv, 60.00)]
    public void Arac_tipi_katsayilari_bir_saatlik_tarifeye_dogru_uygulanir(AracTipi aracTipi, decimal beklenen)
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 50m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);

        decimal ucret = servis.Hesapla(giris, giris.AddMinutes(45), aracTipi);

        Assert.Equal(beklenen, ucret);
    }

    [Fact]
    public void Uzun_sureli_kalista_kademeli_sure_indirimi_uygulanir()
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 100m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero);

        // 3 saat -> <= 4 kademesi (0.95) -> 3 * 100 * 0.95 = 285
        decimal ucSaat = servis.Hesapla(giris, giris.AddHours(3), AracTipi.Otomobil);
        // 6 saat -> <= 12 kademesi (0.85) -> 6 * 100 * 0.85 = 510
        decimal altiSaat = servis.Hesapla(giris, giris.AddHours(6), AracTipi.Otomobil);

        Assert.Equal(285m, ucSaat);
        Assert.Equal(510m, altiSaat);
    }

    [Fact]
    public void Cikis_zamani_giris_zamanindan_onceyse_istisna_firlatir()
    {
        UcretlendirmeServisi servis = ServisOlustur();
        var giris = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            servis.Hesapla(giris, giris.AddMinutes(-1), AracTipi.Otomobil));
    }

    [Fact]
    public void Kayip_bilette_ucretsiz_surede_bile_kayip_bilet_ucreti_uygulanir()
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 50m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

        decimal ucret = servis.Hesapla(giris, giris.AddMinutes(5), AracTipi.Otomobil, kayipBiletMi: true);

        Assert.Equal(500m, ucret);
    }

    [Fact]
    public void Kayip_bilette_normal_ucret_tavan_ucreti_asarsa_yuksek_tutar_alinir()
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 100m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);

        // 10 saat -> <= 12 kademesi (0.85) -> 10 * 100 * 0.85 = 850 > 500
        decimal ucret = servis.Hesapla(giris, giris.AddHours(10), AracTipi.Otomobil, kayipBiletMi: true);

        Assert.Equal(850m, ucret);
    }

    [Theory]
    [InlineData(0.50, 25.00)]
    [InlineData(0.75, 12.50)]
    [InlineData(1.00, 0.00)]
    public void Abonelik_indirim_orani_normal_ucrete_dogru_uygulanir(decimal indirimOrani, decimal beklenen)
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 50m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

        decimal ucret = servis.Hesapla(
            giris,
            giris.AddMinutes(45),
            AracTipi.Otomobil,
            kayipBiletMi: false,
            abonelikIndirimOrani: indirimOrani);

        Assert.Equal(beklenen, ucret);
    }

    [Fact]
    public void Kayip_bilette_vip_abone_bile_kayip_bilet_ucretini_oder()
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 50m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

        decimal ucret = servis.Hesapla(
            giris,
            giris.AddHours(2),
            AracTipi.Otomobil,
            kayipBiletMi: true,
            abonelikIndirimOrani: 1.00m);

        Assert.Equal(500m, ucret);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Gecersiz_abonelik_indirim_orani_istisna_firlatir(decimal gecersizOran)
    {
        UcretlendirmeServisi servis = ServisOlustur();
        var giris = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            servis.Hesapla(giris, giris.AddHours(1), AracTipi.Otomobil, abonelikIndirimOrani: gecersizOran));
    }

    [Fact]
    public void Hafta_sonu_giris_veya_cikista_hafta_sonu_carpani_uygulanir()
    {
        UcretlendirmeServisi servis = new(Options.Create(new OtoparkAyarlari
        {
            SaatlikUcret = 100m,
            UcretsizDakika = 15,
            HaftaSonuCarpani = 1.25m,
        }));

        // 2026-12-26 Cumartesi -> 1 saat * 100 * 1.25 = 125 TL
        var cumartesiGiris = new DateTimeOffset(2026, 12, 26, 10, 0, 0, TimeSpan.Zero);
        decimal ucret = servis.Hesapla(cumartesiGiris, cumartesiGiris.AddMinutes(45), AracTipi.Otomobil);

        Assert.Equal(125m, ucret);
    }

    [Fact]
    public void Gunluk_tavan_ucret_aktifken_yirmi_dort_saatlik_dilimler_tavanla_sinirlanir()
    {
        UcretlendirmeServisi servis = new(Options.Create(new OtoparkAyarlari
        {
            SaatlikUcret = 100m,
            UcretsizDakika = 15,
            HaftaSonuCarpani = 1.0m,
            GunlukTavanUcret = 400m,
        }));

        var carsambaGiris = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

        // 20 saat normalde 20 * 100 * 0.75 = 1500 TL -> 1 günlük tavan = 400 TL
        decimal birGun = servis.Hesapla(carsambaGiris, carsambaGiris.AddHours(20), AracTipi.Otomobil);
        // 30 saat -> 2 günlük dilim tavanı = 2 * 400 = 800 TL
        decimal ikiGun = servis.Hesapla(carsambaGiris, carsambaGiris.AddHours(30), AracTipi.Otomobil);

        Assert.Equal(400m, birGun);
        Assert.Equal(800m, ikiGun);
    }

    [Fact]
    public void Ozel_ucret_stratejisi_enjekte_edildiginde_servis_o_stratejiyi_kullanir()
    {
        var ayarlar = Options.Create(new OtoparkAyarlari());
        var sabitStrateji = new SabitUcretStratejisi(120m);
        var servis = new UcretlendirmeServisi(ayarlar, sabitStrateji);
        var giris = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);

        decimal indirimli = servis.Hesapla(giris, giris.AddHours(3), AracTipi.Otomobil, abonelikIndirimOrani: 0.50m);

        Assert.Equal(60m, indirimli);
    }

    [Fact]
    public void On_iki_saat_ustu_kalista_en_yuksek_sure_indirimi_ve_gecersiz_arac_tipinde_istisna_uygulanir()
    {
        UcretlendirmeServisi servis = ServisOlustur(saatlikUcret: 100m, ucretsizDakika: 15);
        var giris = new DateTimeOffset(2026, 12, 23, 8, 0, 0, TimeSpan.Zero);

        // 16 saat -> > 12 kademesi (0.75) -> 16 * 100 * 0.75 = 1200 TL
        decimal onAltiSaat = servis.Hesapla(giris, giris.AddHours(16), AracTipi.Otomobil);

        Assert.Equal(1200m, onAltiSaat);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            servis.Hesapla(giris, giris.AddHours(1), (AracTipi)99));
    }

    private sealed class SabitUcretStratejisi(decimal sabitTutar) : IUcretStratejisi
    {
        public decimal BazUcretHesapla(DateTimeOffset girisZamani, DateTimeOffset cikisZamani, AracTipi aracTipi) =>
            sabitTutar;
    }
}
