namespace Cekirdek.Modeller;

public sealed record AracTipiCiroDetayi(
    AracTipi AracTipi,
    int IslemAdedi,
    decimal ToplamCiro);

public sealed record GunlukCiroOzeti(
    DateOnly Tarih,
    int TamamlananIslemAdedi,
    decimal ToplamCiro,
    double OrtalamaKalisDakika,
    IReadOnlyList<AracTipiCiroDetayi> AracTipiDagilimi)
{
    public bool Equals(GunlukCiroOzeti? other)
    {
        if (other is null)
            return false;

        if (ReferenceEquals(this, other))
            return true;

        return Tarih == other.Tarih &&
               TamamlananIslemAdedi == other.TamamlananIslemAdedi &&
               ToplamCiro == other.ToplamCiro &&
               OrtalamaKalisDakika.Equals(other.OrtalamaKalisDakika) &&
               AracTipiDagilimi.SequenceEqual(other.AracTipiDagilimi);
    }

    public override int GetHashCode()
    {
        var ozet = new HashCode();
        ozet.Add(Tarih);
        ozet.Add(TamamlananIslemAdedi);
        ozet.Add(ToplamCiro);
        ozet.Add(OrtalamaKalisDakika);
        foreach (AracTipiCiroDetayi detay in AracTipiDagilimi)
            ozet.Add(detay);

        return ozet.ToHashCode();
    }
}
