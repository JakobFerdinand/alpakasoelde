using DashboardApi.Features.Produkte;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Fakes;
internal sealed class InMemoryProduktStore(params ProduktEntity[] seed) : IProduktStore
{
	public List<ProduktEntity> Entities { get; } = [.. seed];

	public int UpdateCount { get; private set; }

	public Task<IReadOnlyList<ProduktEntity>> GetAllAsync(CancellationToken cancellationToken)
		=> Task.FromResult<IReadOnlyList<ProduktEntity>>(Entities);

	public Task<ProduktEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
		=> Task.FromResult(Entities.Find(e => e.RowKey == id));

	public Task AddAsync(ProduktEntity entity, CancellationToken cancellationToken)
	{
		Entities.Add(entity);
		return Task.CompletedTask;
	}

	public Task UpdateAsync(ProduktEntity entity, CancellationToken cancellationToken)
	{
		UpdateCount++;
		int index = Entities.FindIndex(e => e.RowKey == entity.RowKey);
		if (index >= 0)
		{
			Entities[index] = entity;
		}
		return Task.CompletedTask;
	}

	public static ProduktEntity Produkt(string id, string name, double preis, DateTimeOffset? sortimentAus = null) => new()
	{
		RowKey = id,
		Name = name,
		Preis = preis,
		SortimentAus = sortimentAus
	};
}
