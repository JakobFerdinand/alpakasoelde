using Azure;
using Azure.Data.Tables;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Produkte;

public interface IProduktStore
{
	Task<IReadOnlyList<ProduktEntity>> GetAllAsync(CancellationToken cancellationToken);
	Task<ProduktEntity?> GetByIdAsync(string id, CancellationToken cancellationToken);
	Task AddAsync(ProduktEntity entity, CancellationToken cancellationToken);
	Task UpdateAsync(ProduktEntity entity, CancellationToken cancellationToken);
}

public sealed class TableProduktStore(TableServiceClient tableServiceClient) : IProduktStore
{
	private const string TableName = "produkte";
	private readonly TableServiceClient _tableServiceClient = tableServiceClient;

	public Task<IReadOnlyList<ProduktEntity>> GetAllAsync(CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);
		var entities = tableClient
			.Query<ProduktEntity>()
			.ToList();
		return Task.FromResult<IReadOnlyList<ProduktEntity>>(entities);
	}

	public async Task<ProduktEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);

		try
		{
			var response = await tableClient.GetEntityAsync<ProduktEntity>(ProduktEntity.ProduktePartition, id, cancellationToken: cancellationToken).ConfigureAwait(false);
			return response.Value;
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			return null;
		}
	}

	public async Task AddAsync(ProduktEntity entity, CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);
		await tableClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
		await tableClient.AddEntityAsync(entity, cancellationToken).ConfigureAwait(false);
	}

	public async Task UpdateAsync(ProduktEntity entity, CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);
		await tableClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
		await tableClient.UpdateEntityAsync(entity, ETag.All, TableUpdateMode.Replace, cancellationToken).ConfigureAwait(false);
	}
}
