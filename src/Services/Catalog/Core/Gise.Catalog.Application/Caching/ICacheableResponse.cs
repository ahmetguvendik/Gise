namespace Gise.Catalog.Application.Caching;

// İzleyiciye göre değişen yanıt (taslak) önbelleğe yazılmaz; yoksa başkasına sızar.
public interface ICacheableResponse
{
    bool CanBeCached { get; }
}
