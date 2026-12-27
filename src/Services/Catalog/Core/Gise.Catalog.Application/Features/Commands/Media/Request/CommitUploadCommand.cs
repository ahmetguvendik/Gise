using Gise.Catalog.Application.Features.Commands.Media.Response;
using MediatR;

namespace Gise.Catalog.Application.Features.Commands.Media.Request;

public sealed class CommitUploadCommand : IRequest<CommitUploadResponse>
{
    public string Key { get; set; } = string.Empty;
}
