using Gise.Catalog.Application.Features.Commands.Media.Response;
using MediatR;

namespace Gise.Catalog.Application.Features.Commands.Media.Request;

public sealed class CreateUploadUrlCommand : IRequest<CreateUploadUrlResponse>
{
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
}
