namespace Cekirdek.Modeller;

public sealed record TipDolulukDetayi(
    ParkYeriTipi Tip,
    int Toplam,
    int Dolu,
    int Bos);

public sealed record DolulukOzeti(
    string SubeKodu,
    int ToplamYer,
    int DoluYer,
    int BosYer,
    double DolulukOrani,
    IReadOnlyList<TipDolulukDetayi> TipDagilimi)
{
    public bool Equals(DolulukOzeti? other)
    {
        if (other is null)
            return false;

        if (ReferenceEquals(this, other))
            return true;

        return SubeKodu == other.SubeKodu &&
               ToplamYer == other.ToplamYer &&
               DoluYer == other.DoluYer &&
               BosYer == other.BosYer &&
               DolulukOrani.Equals(other.DolulukOrani) &&
               TipDagilimi.SequenceEqual(other.TipDagilimi);
    }

    public override int GetHashCode()
    {
        var ozet = new HashCode();
        ozet.Add(SubeKodu);
        ozet.Add(ToplamYer);
        ozet.Add(DoluYer);
        ozet.Add(BosYer);
        ozet.Add(DolulukOrani);
        foreach (TipDolulukDetayi detay in TipDagilimi)
            ozet.Add(detay);

        return ozet.ToHashCode();
    }
}
