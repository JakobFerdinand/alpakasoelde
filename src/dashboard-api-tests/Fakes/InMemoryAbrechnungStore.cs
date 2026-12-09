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
