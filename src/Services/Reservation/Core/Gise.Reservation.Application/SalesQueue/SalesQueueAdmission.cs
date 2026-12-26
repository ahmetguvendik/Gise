using Gise.Reservation.Application.Features.Queries.SalesQueue.Response;

namespace Gise.Reservation.Application.SalesQueue;

// Sıradan içeri alma kuralı. Satış açıldığı an ilk dakikanın kontenjanı alınır, sonra aynı hızla sürekli devam edilir;
// arkada çalışan bir iş yoktur, içeri alınan sayısı her soruluşta satış saatinden hesaplanır. Aynı hesap hem sıra
// durumunu (reservation-api) hem koltuk tutmayı (reservation-command-worker) belirler: ikisinde QueueAdmitPerMinute aynı olmalı.
public static class SalesQueueAdmission
{
    public static long AdmittedCount(int perMinute, DateTime salesStartsAt, DateTime now)
        => now < salesStartsAt ? 0 : (long)(perMinute * (1 + (now - salesStartsAt).TotalMinutes));

    public static SalesQueueStatusResponse Status(DateTime? salesStartsAt, long? rank, int perMinute, DateTime now)
    {
        var status = new SalesQueueStatusResponse { SalesStartsAt = salesStartsAt, ServerTime = now, Joined = rank is not null };

        // Satış saati verilmemiş etkinlikte sıra yoktur.
        if (salesStartsAt is not { } start)
        {
            status.Admitted = true;
            return status;
        }

        // Açılmadan önce sıra gösterilmez; kalan süre satışın açılmasınadır.
        if (now < start)
        {
            status.WaitSeconds = (int)Math.Ceiling((start - now).TotalSeconds);
            return status;
        }

        if (rank is not { } position)
            return status;

        var admitted = AdmittedCount(perMinute, start, now);
        status.Admitted = position < admitted;
        if (!status.Admitted)
        {
            status.Ahead = position - admitted;
            status.WaitSeconds = (int)Math.Ceiling((status.Ahead + 1) * 60.0 / perMinute);
        }

        return status;
    }
}
