using System.Net;
using Azure;
using DashboardApi.Features.Abrechnung;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Fakes;
internal sealed class InMemoryAbrechnungStore(params AbrechnungEntity[] seed) : IAbrechnungStore
{
	public List<AbrechnungEntity> Entities { get; } = [.. seed];

	public int UpdateCount { get; private set; }

	public int DeleteCount { get; private set; }
	public int TransactionCount { get; private set; }
	public bool FailNextTransaction { get; set; }
	private int _version;

	public Task<IReadOnlyList<AbrechnungEntity>> GetAllAsync(CancellationToken cancellationToken)
		=> Task.FromResult<IReadOnlyList<AbrechnungEntity>>(Entities);

	public Task<AbrechnungEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
		=> Task.FromResult(Entities.Find(e => e.RowKey == id));

	public Task AddAsync(AbrechnungEntity entity, CancellationToken cancellationToken)
	{
		Entities.Add(entity);
		return Task.CompletedTask;
	}

	public Task UpdateAsync(AbrechnungEntity entity, CancellationToken cancellationToken)
	{
		UpdateCount++;
		int index = Entities.FindIndex(e => e.RowKey == entity.RowKey);
		if (index >= 0)
		{
			Entities[index] = entity;
		}
		return Task.CompletedTask;
	}

	public Task DeleteAsync(string id, CancellationToken cancellationToken)
	{
		int index = Entities.FindIndex(e => e.RowKey == id);
		if (index < 0)
		{
			throw new RequestFailedException((int)HttpStatusCode.NotFound, "boom");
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
			gespeichert.ETag = new ETag((++_version).ToString());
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
