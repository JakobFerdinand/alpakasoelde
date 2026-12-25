using System.Net;
using Azure;
using Azure.Data.Tables;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Messages;

/// <summary>Nur lesen: mehr bekommt der Assistent nicht.</summary>
public interface IMessageReader
{
	Task<IReadOnlyList<MessageEntity>> GetAllAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Der eine Zugang des Dashboards zur Tabelle <c>messages</c>. Was eine Zeile bedeutet, steht nicht im Store,
/// sondern in <see cref="MessageRules"/>. Die Jobs-App hat ihren eigenen Store.
/// </summary>
public interface IMessageStore : IMessageReader
{
	/// <summary>Setzt nur das Lesefeld; <c>false</c>, wenn es die Nachricht nicht gibt.</summary>
	Task<bool> SetReadAsync(string rowKey, bool read, CancellationToken cancellationToken);

	/// <summary><c>false</c>, wenn es die Nachricht nicht gibt.</summary>
	Task<bool> DeleteAsync(string rowKey, CancellationToken cancellationToken);
}

public sealed class TableMessageStore(TableServiceClient tableServiceClient) : IMessageStore
{
	private const string Partition = "ContactPartition";

	private TableClient Table => tableServiceClient.GetTableClient("messages");

	public async Task<IReadOnlyList<MessageEntity>> GetAllAsync(CancellationToken cancellationToken)
	{
		List<MessageEntity> messages = [];
		await foreach (MessageEntity message in Table.QueryAsync<MessageEntity>(cancellationToken: cancellationToken).ConfigureAwait(false))
		{
			messages.Add(message);
		}
		return messages;
	}

	public async Task<bool> SetReadAsync(string rowKey, bool read, CancellationToken cancellationToken)
	{
		TableEntity update = new(Partition, rowKey) { ["IsRead"] = read };
		try
		{
			await Table.UpdateEntityAsync(update, ETag.All, TableUpdateMode.Merge, cancellationToken).ConfigureAwait(false);
			return true;
		}
		catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
		{
			return false;
		}
	}

	public async Task<bool> DeleteAsync(string rowKey, CancellationToken cancellationToken)
	{
		// Das SDK wirft bei 404 nicht, es gibt die Antwort zurück.
		Response response = await Table.DeleteEntityAsync(Partition, rowKey, cancellationToken: cancellationToken).ConfigureAwait(false);
		return response.Status != (int)HttpStatusCode.NotFound;
	}
}
