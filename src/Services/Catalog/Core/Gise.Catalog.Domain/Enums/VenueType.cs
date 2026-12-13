namespace Gise.Catalog.Domain.Enums;

// Mekânın biçimi: istemcinin 3D görünümü ve bölümlerin yerleşimi buna göre kurulur (bkz. tasarım 3.4). Koltuk sayısına,
// fiyata ya da satışa etkisi yoktur; yalnızca nasıl çizileceğini söyler.
public enum VenueType
{
    // Düz salon: bölümler sahnenin önünden arkaya doğru sıralanır, bölge ve kat yok sayılır. Eski mekânların hepsi bu.
    Hall,

    // Tiyatro ve opera: sahne çerçevesi, hafif kavisli parter, yükselen balkonlar ve yan localar.
    Theater,

    // Konser salonu: dikdörtgen kutu salon, parter, yan galeriler ve arka balkon.
    ConcertHall,

    // Açıkhava amfisi: sahneyi yay biçiminde saran, yükselen basamaklar.
    Amphitheater,

    // Arena ve spor salonu: bir uçta sahne, önünde saha, etrafında alt ve üst tribünler.
    Arena
}
