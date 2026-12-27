using Gise.Identity.Application.Common;
using Gise.Identity.Application.Features.Queries.User.Response;
using MediatR;

namespace Gise.Identity.Application.Features.Queries.User.Request;

// Search nullable: boş "?search=" null gelir, zorunlu sayılmasın.
public sealed class SearchUsersQuery : IRequest<PagedResult<SearchUsersResponse>>
{
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}
