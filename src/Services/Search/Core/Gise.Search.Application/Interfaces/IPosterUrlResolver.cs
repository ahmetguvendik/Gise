namespace Gise.Search.Application.Interfaces;

// Biçim Catalog'un ürettiğiyle aynı olmalı.
public interface IPosterUrlResolver
{
    string? ResolveUrl(string? posterKey);

    string? ResolveSrcset(string? posterKey);
}
