using Cekirdek.Modeller;

namespace Cekirdek;

/// <summary>
/// Park süresi, araç tipi ve zaman dilimine göre baz park ücretini hesaplayan strateji soyutlaması.
/// </summary>
public interface IUcretStratejisi
{
    decimal BazUcretHesapla(DateTimeOffset girisZamani, DateTimeOffset cikisZamani, AracTipi aracTipi);
}
