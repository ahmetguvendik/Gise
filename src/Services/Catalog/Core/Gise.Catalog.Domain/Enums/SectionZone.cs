namespace Gise.Catalog.Domain.Enums;

// Bölümün sahneye göre yönü, seyircinin bakışından: Center sahnenin tam karşısı, Left ve Right yanları, CenterLeft ve
// CenterRight ikisinin arası (çapraz). Behind* sahnenin arkasındaki koltuklar; yalnızca amfi ve arenada anlamlıdır.
// Hangi kata ve nasıl çizileceği mekân tipine bağlıdır (bkz. VenueType, Section.Level).
public enum SectionZone
{
    Center,
    CenterLeft,
    CenterRight,
    Left,
    Right,
    BehindLeft,
    BehindRight,
    Behind
}
