using DashboardApi.Features.Events;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Fakes;

internal sealed class InMemoryEventStore(params EventEntity[] seed) : Events.IEventStore
{
	public List<EventEntity> Entities { get; } = [.. seed];

	public Task<IReadOnlyList<EventEntity>> GetAllAsync(CancellationToken cancellationToken)
		=> Task.FromResult<IReadOnlyList<EventEntity>>(Entities);

	public Task AddAsync(EventEntity entity, CancellationToken cancellationToken)
	{
		Entities.Add(entity);
		return Task.CompletedTask;
	}

	public static EventEntity Ereignis(string sharedEventId, string eventType, DateTimeOffset datum, double? cost, string? kommentar = null) => new()
	{
		SharedEventId = sharedEventId,
		EventType = eventType,
		EventDate = datum,
		Cost = cost,
		Comment = kommentar
	};
}
