using Gise.Identity.Application.Features.Queries.Account.Response;
using MediatR;

namespace Gise.Identity.Application.Features.Queries.Account.Request;

public sealed class GetMyActivityQuery : IRequest<IReadOnlyList<GetMyActivityResponse>>
{
    public string UserId { get; set; } = string.Empty;
}
