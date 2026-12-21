using Azure;
using DashboardApi.Features.Alpakas;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Fakes;

/// <summary>In-memory <see cref="IAlpakaStore"/>: the table is a list, images are recorded and "signed" with a '?sas' suffix.</summary>
internal sealed class InMemoryAlpakaStore(params AlpakaEntity[] seed) : IAlpakaStore
{
	public List<AlpakaEntity> Entities { get; } = [.. seed];

	public List<(AlpakaEntity Entity, ETag ETag)> Updates { get; } = [];

	/// <summary>Url the next stored image gets.</summary>
	public string? StoredImageUrl { get; set; } = "https://storage/alpakas/neu.jpg";

	/// <summary>Replacement urls handed to <see cref="StoreImageAsync"/>, null for a first upload.</summary>
	public List<string?> ReplacedUrls { get; } = [];

	/// <summary>When set, <see cref="StoreImageAsync"/> rejects the image like the blob adapter does.</summary>
	public string? RejectImageWith { get; set; }

	public Task<IReadOnlyList<AlpakaEntity>> GetAllAsync(CancellationToken cancellationToken)
		=> Task.FromResult<IReadOnlyList<AlpakaEntity>>(Entities);

	public Task<AlpakaEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
		=> Task.FromResult(Entities.Find(entity => entity.RowKey == id));

	public Task AddAsync(AlpakaEntity entity, CancellationToken cancellationToken)
	{
		Entities.Add(entity);
		return Task.CompletedTask;
	}

	public Task UpdateAsync(AlpakaEntity entity, ETag etag, CancellationToken cancellationToken)
	{
		Updates.Add((entity, etag));
		return Task.CompletedTask;
	}

	public Task<string?> StoreImageAsync(AlpakaImagePayload image, string? replacingUrl, CancellationToken cancellationToken)
	{
		ReplacedUrls.Add(replacingUrl);
		return RejectImageWith is null
			? Task.FromResult(StoredImageUrl)
			: throw new InvalidOperationException(RejectImageWith);
	}

	public string? SignedImageUrl(string? storedUrl)
		=> string.IsNullOrWhiteSpace(storedUrl) ? null : $"{storedUrl}?sas";
}
