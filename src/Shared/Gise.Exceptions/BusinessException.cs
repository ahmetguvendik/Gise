namespace Gise.Exceptions;

// İstek biçim olarak doğru ama iş kuralına aykırı. → 422
public class BusinessException : AppException
{
    public BusinessException(string errorCode, string message, string description)
        : base(422, errorCode, message, description)
    {
    }

    // Admin kendi admin rolünü kaldıramaz: sistem hiçbir an adminsiz kalmasın (işlemi yapan hep admin).
    public static BusinessException CannotRevokeOwnAdmin() => new(
        ErrorCodes.User.CannotRevokeOwnAdmin,
        "Kendi yönetici rolünüzü kaldıramazsınız.",
        "Admin rolü başka bir admin tarafından alınabilir.");

    // Admin kendi hesabını devre dışı bırakamaz: kendini dışarıda bırakırdı, sistem adminsiz kalabilirdi.
    public static BusinessException CannotDisableSelf() => new(
        ErrorCodes.User.CannotDisableSelf,
        "Kendi hesabınızı devre dışı bırakamazsınız.",
        "Hesap başka bir admin tarafından devre dışı bırakılabilir.");

    // E-postasını doğrulamamış hesabın sahibi belli değil (adres başkasının olabilir); ona yetki verilmez. Daha önce
    // verilmiş rol alınabilir.
    public static BusinessException UserEmailNotVerified(string userId) => new(
        ErrorCodes.User.EmailNotVerified,
        "E-postasını doğrulamamış kullanıcıya rol verilemez. Kullanıcı önce e-posta adresini doğrulamalı.",
        $"'{userId}' ID'li kullanıcının e-postası doğrulanmamış.");

    public static BusinessException VenueHasEvents(Guid venueId) => new(
        ErrorCodes.Venue.HasEvents,
        "Bu mekânda etkinlik olduğu için bölüm düzeni değiştirilemez ve mekân silinemez.",
        $"'{venueId}' ID'li mekânda en az bir etkinlik (taslak dahil) var.");

    public static BusinessException EventCancelled(Guid eventId) => new(
        ErrorCodes.Event.Cancelled,
        "İptal edilmiş etkinlikte değişiklik yapılamaz.",
        $"'{eventId}' ID'li etkinlik iptal edilmiş.");

    public static BusinessException EventStarted(Guid eventId) => new(
        ErrorCodes.Event.AlreadyStarted,
        "Başlamış ya da geçmiş etkinlikte değişiklik yapılamaz.",
        $"'{eventId}' ID'li etkinliğin başlangıç zamanı geçmiş.");

    public static BusinessException OnlyDraftCanBeDeleted(Guid eventId) => new(
        ErrorCodes.Event.NotDraft,
        "Yalnızca taslak etkinlik silinebilir; yayındaki etkinlik iptal edilir.",
        $"'{eventId}' ID'li etkinlik taslak değil.");

    public static BusinessException EventNotDraft(Guid eventId) => new(
        ErrorCodes.Event.NotDraft,
        "Bu işlem yalnızca taslak etkinlikte yapılabilir.",
        $"'{eventId}' ID'li etkinlik taslak değil.");

    public static BusinessException EventInReview(Guid eventId) => new(
        ErrorCodes.Event.InReview,
        "Onay bekleyen etkinlik değiştirilemez; önce onaydan geri çekin.",
        $"'{eventId}' ID'li etkinlik admin onayı bekliyor.");

    public static BusinessException EventNotInReview(Guid eventId) => new(
        ErrorCodes.Event.NotInReview,
        "Etkinlik onay beklemiyor.",
        $"'{eventId}' ID'li etkinlik onaya gönderilmemiş.");

    public static BusinessException DraftCannotBeCancelled(Guid eventId) => new(
        ErrorCodes.Event.NotPublished,
        "Taslak etkinlik iptal edilmez, silinir.",
        $"'{eventId}' ID'li etkinlik henüz yayınlanmamış.");

    public static BusinessException VenueLocked(Guid eventId) => new(
        ErrorCodes.Event.VenueLocked,
        "Yayındaki etkinliğin mekânı değiştirilemez.",
        $"'{eventId}' ID'li etkinliğin koltuk stoğu mekânın koltuklarıyla kuruldu.");

    public static BusinessException SalesAlreadyStarted(Guid eventId) => new(
        ErrorCodes.Event.SalesAlreadyStarted,
        "Satış açıldıktan sonra satış başlangıcı değiştirilemez.",
        $"'{eventId}' ID'li etkinliğin satışı açılmış.");

    public static BusinessException SalesStartInPast(Guid eventId) => new(
        ErrorCodes.Event.SalesStartInPast,
        "Satış başlangıcı gelecekte olmalıdır.",
        $"'{eventId}' ID'li etkinlik için geçmiş bir satış başlangıcı gönderildi.");

    public static BusinessException SalesNotStarted(Guid eventId) => new(
        ErrorCodes.Stock.SalesNotStarted,
        "Bu etkinliğin biletleri henüz satışa açılmadı.",
        $"'{eventId}' ID'li etkinliğin satış başlangıcı gelmedi.");

    public static BusinessException NotAdmitted(Guid eventId) => new(
        ErrorCodes.Hold.NotAdmitted,
        "Bekleme sırasında sıranız henüz gelmedi. Etkinlik sayfasını açıp sıranızı bekleyin.",
        $"'{eventId}' ID'li etkinlikte müşteri bekleme sırasından geçmemiş.");

    public static BusinessException EventNotPublished(Guid eventId) => new(
        ErrorCodes.Event.NotPublished,
        "Etkinlik yayında değil.",
        $"'{eventId}' ID'li etkinlik satışa açık değil; koltukları yalnızca yayındaki etkinlik için verilir.");

    public static BusinessException EventAlreadyStarted(Guid eventId) => new(
        ErrorCodes.Event.AlreadyStarted,
        "Başlamış ya da geçmiş etkinlik yayınlanamaz.",
        $"'{eventId}' ID'li etkinliğin başlangıç zamanı geçmiş.");

    public static BusinessException MissingSectionPrices(IEnumerable<string> sectionNames) => new(
        ErrorCodes.Price.MissingSections,
        "Mekânın her bölümünün fiyatı girilmelidir.",
        $"Fiyatı olmayan bölümler: {string.Join(", ", sectionNames)}.");

    public static BusinessException SectionNotInVenue(Guid sectionId) => new(
        ErrorCodes.Price.SectionNotInVenue,
        "Fiyat girilen bölümlerden biri bu etkinliğin mekânına ait değil.",
        $"'{sectionId}' ID'li bölüm etkinliğin mekânında yok.");

    public static BusinessException MediaTypeNotAllowed(IEnumerable<string> allowedContentTypes) => new(
        ErrorCodes.Media.TypeNotAllowed,
        "Bu dosya türü yüklenemez.",
        $"İzin verilen türler: {string.Join(", ", allowedContentTypes)}.");

    public static BusinessException MediaTooLarge(long maxSizeBytes) => new(
        ErrorCodes.Media.TooLarge,
        "Dosya boyutu sınırı aşıyor.",
        $"En fazla {maxSizeBytes / (1024 * 1024)} MB yükleyebilirsiniz.");

    public static BusinessException MediaTooManyPixels(int maxMegapixels) => new(
        ErrorCodes.Media.TooLarge,
        "Görselin çözünürlüğü çok yüksek.",
        $"En fazla {maxMegapixels} megapiksel olabilir.");

    public static BusinessException MediaNotFound() => new(
        ErrorCodes.Media.NotFound,
        "Yüklenen dosya bulunamadı.",
        "Yükleme tamamlanmamış ya da geçici dosyanın süresi dolmuş olabilir.");

    public static BusinessException MediaCorruptContent() => new(
        ErrorCodes.Media.CorruptContent,
        "Dosya içeriği türüyle uyuşmuyor.",
        "Dosya bozuk olabilir ya da uzantısı gerçek içeriğini yansıtmıyor.");

    public static BusinessException EventNotOnSale(Guid eventId) => new(
        ErrorCodes.Stock.NotOnSale,
        "Bu etkinlik satışta değil.",
        $"'{eventId}' ID'li etkinlik iptal edilmiş ya da başlamış.");

    public static BusinessException SeatsNotInEvent(IEnumerable<Guid> seatIds) => new(
        ErrorCodes.Hold.SeatNotInEvent,
        "Seçilen koltuklardan biri bu etkinliğe ait değil.",
        $"Etkinlikte olmayan koltuklar: {string.Join(", ", seatIds)}.");

    public static BusinessException OrderNotCancellable(Guid orderId) => new(
        ErrorCodes.Order.NotCancellable,
        "Bu siparişten şu an vazgeçilemez.",
        $"'{orderId}' ID'li siparişin koltukları henüz tutulmadı ya da sipariş kapandı.");

    public static BusinessException OrderNotPayable(Guid orderId) => new(
        ErrorCodes.Order.NotPayable,
        "Bu sipariş şu an ödenemez.",
        $"'{orderId}' ID'li siparişin koltukları henüz tutulmadı, ödemesi sürüyor ya da sipariş kapandı.");

    public static BusinessException HoldNotActive(Guid orderId) => new(
        ErrorCodes.Hold.NotActive,
        "Koltukların tutulması sona erdiği için satış tamamlanamadı.",
        $"'{orderId}' ID'li siparişin koltukları bırakılmış (süre doldu ya da etkinlik iptal edildi).");

    public static BusinessException TicketCancelled(Guid ticketId) => new(
        ErrorCodes.Ticket.Cancelled,
        "Bu bilet iptal edilmiş.",
        $"'{ticketId}' ID'li bilet geçersiz (etkinlik iptal edildi ya da bilet iade edildi).");

    public static BusinessException TicketEventCancelled(Guid eventId) => new(
        ErrorCodes.Ticket.EventCancelled,
        "Etkinlik iptal edildiği için bilet çıkarılmadı.",
        $"'{eventId}' ID'li etkinlik ödeme sırasında iptal edildi.");

    public static BusinessException HoldOrderClosed(Guid orderId) => new(
        ErrorCodes.Hold.OrderClosed,
        "Sipariş kapandığı için koltuklar tutulmadı.",
        $"'{orderId}' ID'li siparişin koltukları daha önce bırakıldı (vazgeçildi ya da süresi doldu).");

    public static BusinessException CustomerSeatLimit(Guid eventId, int limit, int owned) => new(
        ErrorCodes.Hold.CustomerSeatLimit,
        owned > 0
            ? $"Bu etkinlik için hesap başına en fazla {limit} bilet alınabilir; daha önce {owned} bilet aldınız."
            : $"Bu etkinlik için hesap başına en fazla {limit} bilet alınabilir.",
        $"'{eventId}' ID'li etkinlikte müşterinin satılmış ya da tutulan {owned} koltuğu var; istenenlerle birlikte sınır ({limit}) aşılıyor.");

    public static BusinessException UnpaidHoldQuota(Guid eventId, int quotaMinutes) => new(
        ErrorCodes.Hold.UnpaidQuota,
        "Bu etkinlikte ödemesini tamamlamadan koltuk bekletme hakkınız doldu. En geç 24 saat sonra yeniden deneyebilirsiniz.",
        $"'{eventId}' ID'li etkinlikte müşterinin son 24 saatte ödenmeden bırakılan tutmaları {quotaMinutes} dakikalık kotayı dolduruyor.");

    public static BusinessException TicketNotTransferable(Guid ticketId) => new(
        ErrorCodes.Ticket.NotTransferable,
        "Kullanılmış bilet aktarılamaz.",
        $"'{ticketId}' ID'li bilet girişte okutulmuş.");

    public static BusinessException TicketAlreadyTransferred(Guid ticketId) => new(
        ErrorCodes.Ticket.AlreadyTransferred,
        "Bu bilet daha önce aktarıldı; bir bilet yalnızca bir kez aktarılabilir.",
        $"'{ticketId}' ID'li bilet size aktarımla geldi.");

    public static BusinessException TicketTransferClosed(Guid ticketId, int cutoffHours) => new(
        ErrorCodes.Ticket.TransferClosed,
        $"Etkinliğe {cutoffHours} saatten az kaldığı için bilet aktarılamaz.",
        $"'{ticketId}' ID'li biletin aktarım süresi doldu; bekleyen aktarımlar da bu saatte düşer.");

    public static BusinessException TicketTransferToSelf() => new(
        ErrorCodes.Ticket.TransferToSelf,
        "Bileti kendinize aktaramazsınız.",
        "Alıcının e-posta adresi sizinkiyle aynı.");

    // Görevlinin seçtiği etkinlik ile biletin etkinliği farklı; açıklamada biletin asıl etkinliği yazar.
    public static BusinessException TicketWrongEvent(string eventTitle, string venueName) => new(
        ErrorCodes.Ticket.WrongEvent,
        "Bu bilet başka bir etkinliğe ait.",
        $"Bilet '{eventTitle}' ({venueName}) etkinliği için.");

    public static BusinessException CheckInNotOpen(int opensHoursBefore) => new(
        ErrorCodes.Ticket.CheckInNotOpen,
        "Bu etkinlikte giriş henüz başlamadı.",
        $"Kapılar etkinlikten {opensHoursBefore} saat önce açılır.");

    public static BusinessException CheckInClosed(int closesHoursAfter) => new(
        ErrorCodes.Ticket.CheckInClosed,
        "Bu etkinlikte giriş süresi bitti.",
        $"Kapılar etkinlik başladıktan {closesHoursAfter} saat sonra kapanır.");
}
