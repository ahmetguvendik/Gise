using Gise.Search.Domain.Documents;

namespace Gise.Search.Application.Interfaces;

public interface IEventIndex
{
    // Yarıda kalırsa arama eski dizinle devam eder.
    Task<int> ReplaceAllAsync(IAsyncEnumerable<EventDocument> documents, CancellationToken cancellationToken);

    Task<EventSearchResult> SearchAsync(EventSearchCriteria criteria, CancellationToken cancellationToken);

    Task<EventSuggestions> SuggestAsync(string text, DateTime from, int size, CancellationToken cancellationToken);
}

public sealed record EventSearchCriteria(string? Text, string? City, DateTime From, DateTime? To, int Skip, int Take);

public sealed record EventSearchResult(IReadOnlyList<EventDocument> Events, long Total, IReadOnlyList<CityCount> Cities);

public sealed record CityCount(string City, long Count);

public sealed record EventSuggestions(IReadOnlyList<EventDocument> Events, IReadOnlyList<string> Venues, IReadOnlyList<string> Cities);
