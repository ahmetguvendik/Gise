export type EventStatus = 'Draft' | 'PendingReview' | 'Published' | 'Cancelled'

export interface SearchEventItem {
  id: string
  title: string
  startsAt: string
  venueName: string
  city: string
  minPrice: number
  posterUrl: string | null
  posterSrcset: string | null
  soldOut: boolean
  remainingSeats: number | null
}

export interface CityFacet {
  name: string
  count: number
}

export interface SearchEventsResult {
  items: SearchEventItem[]
  total: number
  page: number
  pageSize: number
  cities: CityFacet[]
}

export interface SuggestedEvent {
  id: string
  title: string
  startsAt: string
  venueName: string
  city: string
}

export interface Suggestions {
  events: SuggestedEvent[]
  venues: string[]
  cities: string[]
}

export interface EventPrice {
  sectionId: string
  sectionName: string
  price: number
}

export interface EventDetail {
  id: string
  title: string
  venueId: string
  status: EventStatus
  startsAt: string
  posterUrl: string | null
  posterSrcset: string | null
  organizerId: string
  createdAt: string
  returnReason: string | null
  cancelledAt: string | null
  cancellationReason: string | null
  salesStartsAt: string | null
  prices: EventPrice[]
}

export interface SalesQueueStatus {
  salesStartsAt: string | null
  joined: boolean
  admitted: boolean
  ahead: number
  waitSeconds: number
  serverTime: string
}

export interface MyEvent {
  id: string
  title: string
  status: EventStatus
  startsAt: string
  posterUrl: string | null
  posterSrcset: string | null
  venueId: string
  venueName: string
  city: string
  minPrice: number | null
}

export type PendingEvent = MyEvent

export interface CreateEventInput {
  title: string
  venueId: string
  startsAt: string
  /** Güncellemede de gönderilmeli: boş giderse satış saati kaldırılır. */
  salesStartsAt: string | null
}

export interface CreatedEvent {
  id: string
  title: string
  status: EventStatus
}

export interface PriceInput {
  sectionId: string
  price: number
}

export type VenueType = 'Hall' | 'Theater' | 'ConcertHall' | 'Amphitheater' | 'Arena'

/** Seyircinin bakışından; Behind* sahne arkası, yalnızca arenada kullanılır. */
export type SectionZone = 'Center' | 'CenterLeft' | 'CenterRight' | 'Left' | 'Right' | 'BehindLeft' | 'BehindRight' | 'Behind'

export interface VenueSummary {
  id: string
  name: string
  city: string
  type: VenueType
  sectionCount: number
  seatCount: number
  hasEvents: boolean
}

export interface VenueRow {
  row: string
  seatCount: number
}

export interface VenueSection {
  id: string
  name: string
  /** Yön ve kat (0 = zemin): yalnızca 3D görünümü belirler. */
  zone: SectionZone
  level: number
  rows: VenueRow[]
}

export interface VenueDetail {
  id: string
  name: string
  city: string
  type: VenueType
  hasEvents: boolean
  sections: VenueSection[]
}

export interface VenueSectionInput {
  name: string
  zone: SectionZone
  level: number
  rows: VenueRow[]
}

export interface SeatMap {
  eventId: string
  startsAt: string
  isOnSale: boolean
  soldOut: boolean
  sections: SeatMapSection[]
}

export interface SeatMapSection {
  sectionId: string
  sectionName: string
  price: number
  availableCount: number
  seats: SeatMapSeat[]
}

export type SeatState = 'Available' | 'Held' | 'Sold'

export interface SeatMapSeat {
  seatId: string
  row: string
  number: number
  state: SeatState
  isAvailable: boolean
}

export interface SeatsChanged {
  eventId: string
  state: SeatState
  seatIds: string[]
}

/** AwaitingPayment'ta son red sebebi, kapanan siparişte iptal sebebi failureReason'dadır. */
export type OrderStatus = 'Pending' | 'AwaitingPayment' | 'PaymentProcessing' | 'Completed' | 'Cancelled' | 'Expired' | 'Refunded'

export interface OrderItem {
  seatId: string
  sectionName: string
  row: string
  number: number
  price: number
}

interface OrderEvent {
  eventId: string
  eventTitle: string
  eventStartsAt: string
  venueName: string
  city: string
}

export interface OrderDetail extends OrderEvent {
  id: string
  status: OrderStatus
  totalAmount: number
  expiresAt: string
  failureReason: string | null
  lastPaymentId: string | null
  createdAt: string
  items: OrderItem[]
}

export interface OrderSummary extends OrderEvent {
  id: string
  status: OrderStatus
  totalAmount: number
  seatCount: number
  expiresAt: string
  createdAt: string
}

export interface CreatedOrder {
  orderId: string
  status: OrderStatus
}

/** Expired ve Transferred biletin kendi durumu değil: kapı kapanmış ya da bilet başkasına aktarılmış. */
export type TicketStatus = 'Valid' | 'Used' | 'Cancelled' | 'Expired' | 'Transferred'

export interface TicketItem {
  id: string
  orderId: string
  eventId: string
  eventTitle: string
  eventStartsAt: string
  venueName: string
  city: string
  sectionName: string
  row: string
  number: number
  price: number
  /** Aktarılan bilette boş: kod artık alıcının. */
  code: string
  status: TicketStatus
  checkedInAt: string | null
  transferredAt: string | null
  transferredTo: string | null
  canTransfer: boolean
  transferDeadline: string
  pendingTransfer: PendingTransfer | null
}

export interface PendingTransfer {
  id: string
  toEmail: string
  createdAt: string
}

export interface IncomingTransfer {
  transferId: string
  ticketId: string
  fromName: string
  eventId: string
  eventTitle: string
  eventStartsAt: string
  venueName: string
  city: string
  sectionName: string
  row: string
  number: number
  expiresAt: string
}

export interface OfferedTransfer {
  transferId: string
  toEmail: string
  expiresAt: string
}

export interface AcceptedTransfer {
  ticketId: string
  code: string
}

export interface TicketDownload {
  url: string
  expiresInSeconds: number
}

export interface GateEvent {
  eventId: string
  eventTitle: string
  eventStartsAt: string
  venueName: string
  city: string
  opensAt: string
  closesAt: string
  ticketCount: number
  checkedInCount: number
}

export interface CheckInResult {
  ticketId: string
  eventTitle: string
  eventStartsAt: string
  sectionName: string
  row: string
  number: number
  checkedInAt: string
}

export interface PaymentRequest {
  cardNumber: string
  expiryMonth: number
  expiryYear: number
  cvc: string
}

export interface PaymentAccepted {
  paymentId: string
}

export interface PresignedUpload {
  uploadUrl: string
  key: string
  contentType: string
  expiresInSeconds: number
}

export interface CommitUpload {
  key: string
  url: string | null
}

export interface MediaPolicy {
  maxSizeBytes: number
  allowedContentTypes: string[]
}

export interface ProblemDetails {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
  errorCode?: string
}

/** E-posta salt okunur: değişikliği Keycloak doğrular. */
export interface AccountProfile {
  id: string
  username: string
  email: string
  emailVerified: boolean
  firstName: string
  lastName: string
}

export interface OtpDevice {
  id: string
  label: string
  createdDate?: number
}

/** Zamanlar Unix saniye. */
export interface AccountSession {
  id: string
  ipAddress: string
  started: number
  lastAccess: number
  expires: number
  browser: string
  os: string
  current: boolean
}

export interface AccountActivity {
  time: string
  type: string
  failed: boolean
  error: string | null
  credentialType: string | null
  ipAddress: string | null
}

export interface PagedResult<T> {
  items: T[]
  totalCount: number
  page: number
  pageSize: number
}

export interface CampaignSummary {
  id: string
  title: string
  description: string
  createdAt: string
  /** Alıcı listesi henüz çıkarılmadı. */
  preparing: boolean
  recipientCount: number
  sentCount: number
  skippedCount: number
  failedCount: number
}

export interface CampaignList {
  subscriberCount: number
  campaigns: PagedResult<CampaignSummary>
}

export interface ManagedUser {
  id: string
  email: string
  firstName: string | null
  lastName: string | null
  enabled: boolean
  emailVerified: boolean
  roles: string[]
}

export type HealthStatus = 'Healthy' | 'Degraded' | 'Unhealthy' | 'Unknown'

export interface SystemHealthCheck {
  name: string
  status: HealthStatus
  description: string | null
  durationMs: number
}

export interface SystemHealthItem {
  name: string
  group: string
  status: HealthStatus
  lastExecuted: string | null
  /** Bu durumda olduğu andan beri (Healthy'den değiştiği an). */
  onStateFrom: string | null
  checks: SystemHealthCheck[]
}

export interface SystemHealth {
  status: HealthStatus
  checkedAt: string
  groups: { name: string; items: SystemHealthItem[] }[]
}

export interface AuditRecord {
  id: string
  timestamp: string
  action: string
  outcome: 'success' | 'failure' | 'unknown' | string
  service: string
  actorId?: string
  actorRoles: string[]
  clientIp?: string
  path?: string
  message?: string
  changes?: string
  target: Record<string, string>
}
