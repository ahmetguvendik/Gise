namespace Gise.Exceptions;

public static class ErrorCodes
{
    public static class General
    {
        public const string ValidationFailed = "VALIDATION_FAILED";
        public const string InternalError = "INTERNAL_SERVER_ERROR";
        public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";
        // Aynı kaydı aynı anda iki işlem değiştirdi (sürüm çakışması).
        public const string ConcurrentUpdate = "CONCURRENT_UPDATE";

        // Servisler değil APISIX üretir (deploy/apisix/seed.sh): istek sınırı aşıldı, tanımsız API yolu ya da yöntemi.
        public const string RateLimitExceeded = "RATE_LIMIT_EXCEEDED";
        public const string RouteNotFound = "ROUTE_NOT_FOUND";
    }

    public static class Auth
    {
        public const string MissingClaim = "AUTH_MISSING_CLAIM";
        public const string EmailNotVerified = "AUTH_EMAIL_NOT_VERIFIED";
        // Ön yüz bu kodu görünce 2FA kodunu yeniden sorup isteği tekrarlar (src/Client/src/auth/twoFactor.ts).
        public const string TwoFactorRequired = "AUTH_TWO_FACTOR_REQUIRED";
    }

    public static class Venue
    {
        public const string NotFound = "VENUE_NOT_FOUND";
        public const string HasEvents = "VENUE_HAS_EVENTS";
    }

    public static class Event
    {
        public const string NotFound = "EVENT_NOT_FOUND";
        public const string NotOwner = "EVENT_NOT_OWNER";
        public const string Cancelled = "EVENT_CANCELLED";
        public const string AlreadyPublished = "EVENT_ALREADY_PUBLISHED";
        public const string NotPublished = "EVENT_NOT_PUBLISHED";
        public const string AlreadyStarted = "EVENT_ALREADY_STARTED";
        public const string NotDraft = "EVENT_NOT_DRAFT";
        public const string VenueLocked = "EVENT_VENUE_LOCKED";
        public const string InReview = "EVENT_IN_REVIEW";
        public const string NotInReview = "EVENT_NOT_IN_REVIEW";
        public const string AdminOnly = "EVENT_ADMIN_ONLY";
        public const string SalesAlreadyStarted = "EVENT_SALES_ALREADY_STARTED";
        public const string SalesStartInPast = "EVENT_SALES_START_IN_PAST";
    }

    public static class Media
    {
        public const string TypeNotAllowed = "MEDIA_TYPE_NOT_ALLOWED";
        public const string TooLarge = "MEDIA_TOO_LARGE";
        public const string NotFound = "MEDIA_NOT_FOUND";
        public const string CorruptContent = "MEDIA_CORRUPT_CONTENT";
    }

    public static class Stock
    {
        public const string NotFound = "STOCK_NOT_FOUND";
        public const string NotOnSale = "STOCK_NOT_ON_SALE";
        public const string SalesNotStarted = "STOCK_SALES_NOT_STARTED";
    }

    public static class Hold
    {
        public const string SeatsUnavailable = "HOLD_SEATS_UNAVAILABLE";
        public const string SeatNotInEvent = "HOLD_SEAT_NOT_IN_EVENT";
        public const string AlreadyActive = "HOLD_ALREADY_ACTIVE";
        public const string OrderClosed = "HOLD_ORDER_CLOSED";
        public const string NotActive = "HOLD_NOT_ACTIVE";
        public const string CustomerSeatLimit = "HOLD_CUSTOMER_SEAT_LIMIT";
        public const string UnpaidQuota = "HOLD_UNPAID_QUOTA";
        public const string NotAdmitted = "HOLD_NOT_ADMITTED";
    }

    public static class Order
    {
        public const string NotFound = "ORDER_NOT_FOUND";
        public const string NotOwner = "ORDER_NOT_OWNER";
        public const string NotCancellable = "ORDER_NOT_CANCELLABLE";
        public const string NotPayable = "ORDER_NOT_PAYABLE";
    }

    public static class Ticket
    {
        public const string NotFound = "TICKET_NOT_FOUND";
        public const string NotOwner = "TICKET_NOT_OWNER";
        public const string AlreadyUsed = "TICKET_ALREADY_USED";
        public const string Cancelled = "TICKET_CANCELLED";
        public const string SeatTaken = "TICKET_SEAT_TAKEN";
        public const string EventCancelled = "TICKET_EVENT_CANCELLED";

        // Kapıda okutma (bkz. tasarım 3.8).
        public const string WrongEvent = "TICKET_WRONG_EVENT";
        public const string CheckInNotOpen = "TICKET_CHECKIN_NOT_OPEN";
        public const string CheckInClosed = "TICKET_CHECKIN_CLOSED";

        // Aktarım (bkz. tasarım 3.8).
        public const string NotTransferable = "TICKET_NOT_TRANSFERABLE";
        public const string AlreadyTransferred = "TICKET_ALREADY_TRANSFERRED";
        public const string TransferClosed = "TICKET_TRANSFER_CLOSED";
        public const string TransferToSelf = "TICKET_TRANSFER_TO_SELF";
        public const string TransferPending = "TICKET_TRANSFER_PENDING";
        public const string TransferNotFound = "TICKET_TRANSFER_NOT_FOUND";
        public const string TransferNotRecipient = "TICKET_TRANSFER_NOT_RECIPIENT";
        public const string TransferNotPending = "TICKET_TRANSFER_NOT_PENDING";
    }

    public static class User
    {
        public const string NotFound = "USER_NOT_FOUND";
        public const string CannotRevokeOwnAdmin = "USER_CANNOT_REVOKE_OWN_ADMIN";
        public const string CannotDisableSelf = "USER_CANNOT_DISABLE_SELF";
        public const string EmailNotVerified = "USER_EMAIL_NOT_VERIFIED";
    }

    public static class Price
    {
        public const string SectionNotInVenue = "PRICE_SECTION_NOT_IN_VENUE";
        public const string MissingSections = "PRICE_MISSING_SECTIONS";
    }
}
