using Azure;
using Azure.Data.Tables;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Abrechnung;

public interface IAbrechnungStore
{
	Task<IReadOnlyList<AbrechnungEntity>> GetAllAsync(CancellationToken cancellationToken);
	Task<AbrechnungEntity?> GetByIdAsync(string id, CancellationToken cancellationToken);
	Task AddAsync(AbrechnungEntity entity, CancellationToken cancellationToken);
	Task UpdateAsync(AbrechnungEntity entity, CancellationToken cancellationToken);
	Task DeleteAsync(string id, CancellationToken cancellationToken);
}

public sealed class TableAbrechnungStore(TableServiceClient tableServiceClient) : IAbrechnungStore
{
	private const string TableName = "abrechnung";
	private readonly TableServiceClient _tableServiceClient = tableServiceClient;

	public Task<IReadOnlyList<AbrechnungEntity>> GetAllAsync(CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);
		var entities = tableClient
			.Query<AbrechnungEntity>()
			.ToList();
		return Task.FromResult<IReadOnlyList<AbrechnungEntity>>(entities);
	}

	public async Task<AbrechnungEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);

		try
		{
			var response = await tableClient.GetEntityAsync<AbrechnungEntity>("AbrechnungPartition", id, cancellationToken: cancellationToken).ConfigureAwait(false);
			return response.Value;
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			return null;
		}
	}

	public async Task AddAsync(AbrechnungEntity entity, CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);
		await tableClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
		await tableClient.AddEntityAsync(entity, cancellationToken).ConfigureAwait(false);
	}

	public async Task UpdateAsync(AbrechnungEntity entity, CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);
		await tableClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
		await tableClient.UpdateEntityAsync(entity, ETag.All, TableUpdateMode.Replace, cancellationToken).ConfigureAwait(false);
	}

	public async Task DeleteAsync(string id, CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient(TableName);
		await tableClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
		await tableClient.DeleteEntityAsync("AbrechnungPartition", id, cancellationToken: cancellationToken).ConfigureAwait(false);
	}
}
