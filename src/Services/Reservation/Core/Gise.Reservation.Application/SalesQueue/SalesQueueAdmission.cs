using Gise.Reservation.Application.Features.Queries.SalesQueue.Response;

namespace Gise.Reservation.Application.SalesQueue;

// QueueAdmitPerMinute iki serviste aynı olmalı: sıra durumu da koltuk tutma da bunu kullanır.
public static class SalesQueueAdmission
{
    public static long AdmittedCount(int perMinute, DateTime salesStartsAt, DateTime now)
        => now < salesStartsAt ? 0 : (long)(perMinute * (1 + (now - salesStartsAt).TotalMinutes));

    public static SalesQueueStatusResponse Status(DateTime? salesStartsAt, long? rank, int perMinute, DateTime now)
    {
        var status = new SalesQueueStatusResponse { SalesStartsAt = salesStartsAt, ServerTime = now, Joined = rank is not null };

        if (salesStartsAt is not { } start)
        {
            status.Admitted = true;
            return status;
        }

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
