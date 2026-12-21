using Azure.Data.Tables;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Personen;

public interface IPersonenStore
{
	/// <summary>Die Namen der Personen in fester Reihenfolge; leer, solange sie nicht eingerichtet sind.</summary>
	Task<IReadOnlyList<string>> GetNamenAsync(CancellationToken cancellationToken);

	/// <summary>Legt die Personen an. Nur beim ersten Einrichten, weil Buchungen die Namen als Text tragen.</summary>
	Task AddAsync(IReadOnlyList<string> namen, CancellationToken cancellationToken);
}

public sealed class TablePersonenStore(TableServiceClient tableServiceClient) : IPersonenStore
{
	private const string TableName = "personen";

	public Task<IReadOnlyList<string>> GetNamenAsync(CancellationToken cancellationToken)
	{
		TableClient tableClient = tableServiceClient.GetTableClient(TableName);
		try
		{
			IReadOnlyList<string> namen = [.. tableClient
				.Query<PersonEntity>(cancellationToken: cancellationToken)
				.OrderBy(person => person.RowKey, StringComparer.Ordinal)
				.Select(person => person.Name)];
			return Task.FromResult(namen);
		}
		catch (Azure.RequestFailedException ex) when (ex.Status == 404)
		{
			// Die Tabelle entsteht erst beim Einrichten.
			return Task.FromResult<IReadOnlyList<string>>([]);
		}
	}

	public async Task AddAsync(IReadOnlyList<string> namen, CancellationToken cancellationToken)
	{
		TableClient tableClient = tableServiceClient.GetTableClient(TableName);
		await tableClient.CreateIfNotExistsAsync(cancellationToken).ConfigureAwait(false);
		for (int i = 0; i < namen.Count; i++)
		{
			await tableClient.AddEntityAsync(new PersonEntity { RowKey = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), Name = namen[i] }, cancellationToken).ConfigureAwait(false);
		}
	}
}
