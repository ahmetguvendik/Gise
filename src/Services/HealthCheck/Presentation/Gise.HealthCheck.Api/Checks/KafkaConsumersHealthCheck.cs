using System.Diagnostics;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Gise.HealthCheck.Api.Checks;

internal sealed record KafkaGroupLimit(string Name, long MaxLag, IReadOnlyList<string> Topics);

// Tüketici grupları (inbox işçileri, denetim işçisi, Logstash): üye var mı, bekleyen mesaj ne kadar, tüketici ilerliyor mu.
// Dışarıdan, tek yerden bakar; işçi kodlarına dokunmaz. Üç kural:
//  1. Gecikme (en yeni offset - onaylı offset, grubun topic'lerinde toplam) eşiği aşarsa sağlıksız. Eşik grup başına
//     (Groups:N:MaxLag), yoksa hedefin MaxLag değeri.
//  2. Grupta üye yoksa (Empty/Dead) kimse okumuyordur: süreç ölmüş ya da gruptan atılmış (denetim tüketicisindeki "boşta
//     kalan tüketici" durumu). Hata vermez, /health yeşil kalır; en hızlı buradan görünür.
//  3. Bekleyen mesaj var ama onaylı offset yoklamalar arasında hiç ilerlemiyorsa tüketici takılmış demektir; düşük hacimli
//     topic'te gecikme eşiğine hiç varmadan da olur.
// Kural 2 ve 3 StallSeconds boyunca sürerse sağlıksız sayılır: bir işçinin yeniden başlaması (üye birkaç saniye yok) ya da
// bir mesaj öbeğini işlemesi uyarı üretmesin. Bu süre dolana kadar açıklamada "dikkat" olarak görünür.
internal sealed class KafkaConsumersHealthCheck : IHealthCheck
{
    private readonly KafkaConnection _connection;
    private readonly string _address;
    private readonly TimeSpan _timeout;
    private readonly IReadOnlyList<KafkaGroupLimit> _groups;
    private readonly TimeSpan _stallAfter;
    private readonly TimeProvider _clock;

    public KafkaConsumersHealthCheck(
        KafkaConnection connection, string address, TimeSpan timeout, IReadOnlyList<KafkaGroupLimit> groups, TimeSpan stallAfter, TimeProvider clock)
    {
        _connection = connection;
        _address = address;
        _timeout = timeout;
        _groups = groups;
        _stallAfter = stallAfter;
        _clock = clock;
    }

    // Ayar açılışta okunur: eksik ya da yanlış ayar ilk yoklamada değil uygulama başlarken hata verir.
    public static IReadOnlyList<KafkaGroupLimit> Limits(IConfigurationSection target)
    {
        var targetName = target["Name"];
        var defaultLag = target.GetValue<long?>("MaxLag");

        var limits = target.GetSection("Groups").GetChildren().Select(group =>
        {
            var name = group["Name"] ?? throw new InvalidOperationException($"Infrastructure:Targets:{targetName}: Groups içinde Name eksik.");
            var maxLag = group.GetValue<long?>("MaxLag") ?? defaultLag
                ?? throw new InvalidOperationException($"Infrastructure:Targets:{targetName}: '{name}' için MaxLag yok (grupta ya da hedefte verilmeli).");
            var topics = group.GetSection("Topics").Get<string[]>() ?? [];

            return topics.Length > 0
                ? new KafkaGroupLimit(name, maxLag, topics)
                : throw new InvalidOperationException($"Infrastructure:Targets:{targetName}: '{name}' için Topics boş (grubun okuduğu topic'ler yazılmalı).");
        }).ToList();

        return limits.Count > 0 ? limits : throw new InvalidOperationException($"Infrastructure:Targets:{targetName}: Groups boş.");
    }

    public static TimeSpan StallAfter(IConfigurationSection target)
    {
        var seconds = target.GetValue<int>("StallSeconds");
        return seconds > 0
            ? TimeSpan.FromSeconds(seconds)
            : throw new InvalidOperationException($"Infrastructure:Targets:{target["Name"]}: StallSeconds eksik (sıfırdan büyük olmalı).");
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var metadata = await Task.Run(() => _connection.Admin.GetMetadata(_timeout), cancellationToken);
            var descriptions = await DescribeAsync();
            var committed = await Task.WhenAll(_groups.Select(group => CommittedAsync(group.Name)));

            return await Task.Run(() => Judge(context.Registration.FailureStatus, metadata, descriptions, committed), cancellationToken);
        }
        catch (KafkaException ex)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, $"{_address} tüketici grupları okunamadı: {ex.Error.Reason}.");
        }
    }

    private async Task<Dictionary<string, ConsumerGroupDescription>> DescribeAsync()
    {
        var names = _groups.Select(group => group.Name).ToList();

        try
        {
            var result = await _connection.Admin.DescribeConsumerGroupsAsync(names, new DescribeConsumerGroupsOptions { RequestTimeout = _timeout });
            return result.ConsumerGroupDescriptions.ToDictionary(description => description.GroupId);
        }
        catch (DescribeConsumerGroupsException ex)
        {
            // Gruplardan biri hatalıysa (hiç oluşmamışsa) çağrı fırlatır; öbürlerinin sonucu istisnanın içinde durur.
            return ex.Results.ConsumerGroupDescriptions.ToDictionary(description => description.GroupId);
        }
    }

    // Kafka bu çağrıda her seferinde tek grup kabul ediyor; gruplar paralel sorulur.
    private async Task<Dictionary<TopicPartition, long>> CommittedAsync(string group)
    {
        var results = await _connection.Admin.ListConsumerGroupOffsetsAsync(
            [new ConsumerGroupTopicPartitions(group, null)],
            new ListConsumerGroupOffsetsOptions { RequestTimeout = _timeout });

        return results.Single().Partitions
            .Where(partition => !partition.Error.IsError)
            .ToDictionary(partition => partition.TopicPartition, partition => partition.Offset.Value);
    }

    private HealthCheckResult Judge(
        HealthStatus failureStatus, Metadata metadata, IReadOnlyDictionary<string, ConsumerGroupDescription> descriptions, IReadOnlyList<Dictionary<TopicPartition, long>> committed)
    {
        var now = _clock.GetUtcNow();
        var budget = Stopwatch.StartNew();
        var problems = new List<string>();
        var pending = new List<string>();
        var data = new Dictionary<string, object>();
        var total = 0L;
        var worst = (Name: string.Empty, Lag: 0L);

        for (var i = 0; i < _groups.Count; i++)
        {
            var group = _groups[i];

            // Hiç oluşmamış grubu Kafka hata (GroupIdNotFound) ya da Dead olarak bildirir; ikisi de "üye yok".
            descriptions.TryGetValue(group.Name, out var description);
            if (description is not null && description.Error.IsError && description.Error.Code != ErrorCode.GroupIdNotFound)
            {
                problems.Add($"{group.Name} durumu okunamadı ({description.Error.Reason})");
                continue;
            }

            var known = description is not null && !description.Error.IsError;
            var state = known ? description!.State.ToString() : "grup yok";
            var members = known ? description!.Members.Count : 0;
            var noMembers = !known || description!.State is ConsumerGroupState.Empty or ConsumerGroupState.Dead;

            var (lag, commits) = Lag(group, metadata, committed[i], budget);

            var watch = _connection.Groups.GetOrAdd(group.Name, _ => new GroupWatch());
            DateTimeOffset? badSince;
            lock (watch)
            {
                // İlk yoklamada kıyaslanacak önceki değer yok: takıldı sayılmaz.
                var stuck = lag > 0 && watch.Seen && watch.Committed == commits;
                badSince = noMembers || stuck ? watch.BadSince ?? now : null;
                watch.BadSince = badSince;
                watch.Committed = commits;
                watch.Seen = true;
            }

            var fragments = new List<string>();
            if (lag > group.MaxLag)
                fragments.Add($"gecikme {Probe.Number(lag)} (eşik {Probe.Number(group.MaxLag)})");

            if (badSince is { } since)
            {
                var seconds = (int)(now - since).TotalSeconds;
                var cause = noMembers
                    ? lag > 0 ? $"üyesiz ({state}), {Probe.Number(lag)} mesaj bekliyor" : $"üyesiz ({state})"
                    : $"{Probe.Number(lag)} mesaj bekliyor, ilerlemiyor";

                if (seconds >= _stallAfter.TotalSeconds)
                    fragments.Add($"{cause}, {seconds} sn'dir");
                else
                    pending.Add($"{group.Name} {cause} ({seconds}/{(int)_stallAfter.TotalSeconds} sn)");
            }

            if (fragments.Count > 0)
                problems.Add($"{group.Name}: {string.Join(", ", fragments)}");

            data[group.Name] = $"{state}, {members} üye, gecikme {Probe.Number(lag)}";
            total += lag;
            if (lag > worst.Lag)
                worst = (group.Name, lag);
        }

        if (problems.Count > 0)
            return new HealthCheckResult(failureStatus, Probe.Problems(problems), data: data);

        var summary = $"{_groups.Count} grup izleniyor, toplam gecikme {Probe.Number(total)}"
            + (worst.Lag > 0 ? $" (en yüksek {worst.Name} {Probe.Number(worst.Lag)})" : string.Empty) + ".";
        return HealthCheckResult.Healthy(pending.Count > 0 ? $"{summary} Dikkat: {string.Join("; ", pending.Take(3))}." : summary, data);
    }

    // Gecikme: grubun topic'lerinin her bölümünde en yeni offset - onaylı offset. Onayı olmayan bölümde tutulan bütün mesajlar
    // bekliyor sayılır. Onaylı offset toplamı takılma tespitinde ilerleme ölçüsü.
    private (long Lag, long Commits) Lag(KafkaGroupLimit group, Metadata metadata, Dictionary<TopicPartition, long> committed, Stopwatch budget)
    {
        long lag = 0, commits = 0;

        foreach (var topic in group.Topics)
        {
            var topicMetadata = metadata.Topics.FirstOrDefault(candidate => candidate.Topic == topic);

            // Topic'in yokluğunu kafka-topics bildirir; burada gecikme hesaplanamaz.
            if (topicMetadata is null || topicMetadata.Error.IsError)
                continue;

            foreach (var partition in topicMetadata.Partitions)
            {
                var watermarks = _connection.Watermarks(topic, partition.PartitionId, KafkaConnection.Remaining(_timeout, budget));
                var hasCommit = committed.TryGetValue(new TopicPartition(topic, partition.PartitionId), out var offset) && offset >= 0;

                commits += hasCommit ? offset : 0;
                lag += Math.Max(0, watermarks.High.Value - (hasCommit ? offset : watermarks.Low.Value));
            }
        }

        return (lag, commits);
    }
}
