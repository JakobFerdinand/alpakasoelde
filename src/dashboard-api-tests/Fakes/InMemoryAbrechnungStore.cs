using System.Net;
using Azure;
using DashboardApi.Features.Abrechnung;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Fakes;
internal sealed class InMemoryAbrechnungStore(params AbrechnungEntity[] seed) : IAbrechnungStore
{
	/// <summary>Gespeicherter Stand; Handler sehen davon nur Kopien, wie bei einer Table-Abfrage.</summary>
	public List<AbrechnungEntity> Entities { get; } = [.. seed.Select(e => e.Kopie())];

	public int UpdateCount { get; private set; }

	public int DeleteCount { get; private set; }
	public int TransactionCount { get; private set; }
	public bool FailNextTransaction { get; set; }
	private int _version;

	private ETag NaechstesETag() => new((++_version).ToString());

	public Task<IReadOnlyList<AbrechnungEntity>> GetAllAsync(CancellationToken cancellationToken)
	{
		EnsureETags();
		return Task.FromResult<IReadOnlyList<AbrechnungEntity>>([.. Entities.Select(e => e.Kopie())]);
	}

	public Task<AbrechnungEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
	{
		EnsureETags();
		return Task.FromResult(Entities.Find(e => e.RowKey == id)?.Kopie());
	}

	/// <summary>Bestand, den ein Test direkt in <see cref="Entities"/> angelegt hat, bekommt wie in Azure Table ein ETag.</summary>
	private void EnsureETags()
	{
		foreach (var e in Entities.Where(e => e.ETag == default)) e.ETag = NaechstesETag();
	}

	public Task AddAsync(AbrechnungEntity entity, CancellationToken cancellationToken)
	{
		if (Entities.Exists(e => e.RowKey == entity.RowKey))
			throw new RequestFailedException((int)HttpStatusCode.Conflict, "Already exists");
		var gespeichert = entity.Kopie();
		gespeichert.ETag = NaechstesETag();
		Entities.Add(gespeichert);
		return Task.CompletedTask;
	}

	/// <summary>Wie <c>UpdateEntityAsync(entity, entity.ETag)</c>: ein leeres ETag gilt unbedingt, ein abweichendes scheitert mit 412.</summary>
	public Task UpdateAsync(AbrechnungEntity entity, CancellationToken cancellationToken)
	{
		EnsureETags();
		int index = Entities.FindIndex(e => e.RowKey == entity.RowKey);
		if (index < 0) throw new RequestFailedException((int)HttpStatusCode.NotFound, "Not found");
		if (entity.ETag != default && Entities[index].ETag != entity.ETag)
			throw new RequestFailedException((int)HttpStatusCode.PreconditionFailed, "Concurrent modification");
		var gespeichert = entity.Kopie();
		gespeichert.ETag = NaechstesETag();
		Entities[index] = gespeichert;
		UpdateCount++;
		return Task.CompletedTask;
	}

	public Task DeleteAsync(string id, CancellationToken cancellationToken)
	{
		int index = Entities.FindIndex(e => e.RowKey == id);
		if (index < 0)
		{
			throw new RequestFailedException((int)HttpStatusCode.NotFound, "Not found");
		}
		Entities.RemoveAt(index);
		DeleteCount++;
		return Task.CompletedTask;
	}

	public Task SchreibeGemeinsamAsync(IReadOnlyList<AbrechnungSchreibvorgang> vorgaenge, CancellationToken cancellationToken)
	{
		if (FailNextTransaction)
		{
			FailNextTransaction = false;
			throw new RequestFailedException(412, "Concurrent modification");
		}
		Assert.Equal(vorgaenge.Count, vorgaenge.Select(v => v.Entity.RowKey).Distinct().Count());
		EnsureETags();
		foreach (var vorgang in vorgaenge)
		{
			var bestand = Entities.Find(e => e.RowKey == vorgang.Entity.RowKey);
			if (vorgang.Art == AbrechnungSchreibart.Anlegen && bestand is not null)
				throw new RequestFailedException(409, "Already exists");
			if (vorgang.Art != AbrechnungSchreibart.Anlegen && (bestand is null || bestand.ETag != vorgang.Entity.ETag))
				throw new RequestFailedException(412, "Concurrent modification");
		}
		foreach (var vorgang in vorgaenge)
		{
			int index = Entities.FindIndex(e => e.RowKey == vorgang.Entity.RowKey);
			if (vorgang.Art == AbrechnungSchreibart.Loeschen)
			{
				Entities.RemoveAt(index);
				DeleteCount++;
				continue;
			}
			var gespeichert = vorgang.Entity.Kopie();
			gespeichert.ETag = NaechstesETag();
			if (index < 0) Entities.Add(gespeichert);
			else { Entities[index] = gespeichert; UpdateCount++; }
		}
		TransactionCount++;
		return Task.CompletedTask;
	}

	public static AbrechnungEntity Buchung(string id, string art, DateTimeOffset datum, double betrag) => new()
	{
		RowKey = id,
		Art = art,
		Datum = datum,
		Bezeichnung = art == "einnahme" ? "Testeinnahme" : "Testausgabe",
		Kategorie = art == "ausgabe" ? "Heu & Futter" : null,
		Anzahl = 1,
		Einzelpreis = betrag,
		Betrag = betrag,
		Bezahlt = true
	};
}
