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
	/// <summary>
	/// Setzt das Lesefeld; <c>false</c>, wenn es die Nachricht nicht gibt. Fehlt der Zeile <c>ReceivedAt</c>, hält
	/// dasselbe Schreiben ihren bisherigen Timestamp dort fest, sonst ginge der Eingang verloren.
	/// </summary>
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
		NullableResponse<TableEntity> row = await Table.GetEntityIfExistsAsync<TableEntity>(Partition, rowKey, select: ["ReceivedAt", "Timestamp"], cancellationToken: cancellationToken).ConfigureAwait(false);
		if (!row.HasValue)
		{
			return false;
		}

		TableEntity update = new(Partition, rowKey) { ["IsRead"] = read };
		if (row.Value!.GetDateTimeOffset("ReceivedAt") is null && row.Value.Timestamp is DateTimeOffset received)
		{
			update["ReceivedAt"] = received;
		}

		try
		{
			// ETag.All genügt: ein zwischenzeitliches Schreiben hätte höchstens denselben Eingang festgehalten.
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
