using Azure;
using DashboardApi.Features.Gutscheine;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Fakes;

internal sealed class InMemoryGutscheinStore(params GutscheinEntity[] seed) : IGutscheinStore
{
    /// <summary>Gespeicherter Stand; Handler sehen davon nur Kopien, wie bei einer Table-Abfrage.</summary>
    public List<GutscheinEntity> Entities { get; } = [.. seed.Select(Kopie)];

    public int UpdateCount { get; private set; }
    private int _version;

    private static GutscheinEntity Kopie(GutscheinEntity entity) => new()
    {
        Gutscheinnummer = entity.Gutscheinnummer,
        Kaufdatum = entity.Kaufdatum,
        Betrag = entity.Betrag,
        EingeloestAm = entity.EingeloestAm,
        VerkauftAn = entity.VerkauftAn,
        PartitionKey = entity.PartitionKey,
        RowKey = entity.RowKey,
        Timestamp = entity.Timestamp,
        ETag = entity.ETag,
    };

    private ETag NaechstesETag() => new((++_version).ToString());

    /// <summary>Bestand, den ein Test direkt in <see cref="Entities"/> angelegt hat, bekommt wie in Azure Table ein ETag.</summary>
    private void EnsureETags()
    {
        foreach (var e in Entities.Where(e => e.ETag == default)) e.ETag = NaechstesETag();
    }

    public Task<IReadOnlyList<GutscheinEntity>> GetAllAsync(CancellationToken cancellationToken)
    {
        EnsureETags();
        return Task.FromResult<IReadOnlyList<GutscheinEntity>>([.. Entities.Select(Kopie)]);
    }

    public Task AddAsync(GutscheinEntity entity, CancellationToken cancellationToken)
    {
        if (Entities.Exists(e => e.RowKey == entity.RowKey))
            throw new RequestFailedException(409, "Already exists");
        var gespeichert = Kopie(entity);
        gespeichert.ETag = NaechstesETag();
        Entities.Add(gespeichert);
        return Task.CompletedTask;
    }

    public Task<GutscheinEntity?> GetByGutscheinnummerAsync(string gutscheinnummer, CancellationToken cancellationToken)
    {
        EnsureETags();
        var gefunden = Entities.Find(e => e.Gutscheinnummer == gutscheinnummer);
        return Task.FromResult(gefunden is null ? null : Kopie(gefunden));
    }

    /// <summary>Wie <c>UpdateEntityAsync(entity, ETag.All)</c>: überschreibt blind, scheitert nur bei unbekanntem Gutschein mit 404.</summary>
    public Task UpdateAsync(GutscheinEntity entity, CancellationToken cancellationToken)
    {
        int index = Entities.FindIndex(e => e.RowKey == entity.RowKey);
        if (index < 0) throw new RequestFailedException(404, "Not found");
        var gespeichert = Kopie(entity);
        gespeichert.ETag = NaechstesETag();
        Entities[index] = gespeichert;
        UpdateCount++;
        return Task.CompletedTask;
    }

    public static GutscheinEntity Gutschein(string gutscheinnummer, DateTimeOffset kaufdatum, DateTimeOffset? eingeloestAm = null) => new()
    {
        Gutscheinnummer = gutscheinnummer,
        RowKey = gutscheinnummer,
        Kaufdatum = kaufdatum,
        Betrag = 50,
        EingeloestAm = eingeloestAm
    };
}
