using Gise.Contracts.Realtime;

namespace Gise.SeatMap.Application.Interfaces;

public interface ISeatUpdateFeed
{
    Task SubscribeAsync(Func<SeatsChanged, Task> onMessage, CancellationToken cancellationToken);
}
