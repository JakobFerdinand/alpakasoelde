using System.Net;
using Azure;
using Azure.Data.Tables;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace DashboardApi.Features.Messages;

public sealed class MarkAllMessagesRead(MarkAllMessagesRead.Handler handler)
{
	[Function("mark-all-messages-read")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = "messages/read-all")] HttpRequestData req)
	{
		Result result = await handler.HandleAsync(req.FunctionContext.CancellationToken).ConfigureAwait(false);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	public sealed record Result(int Count);

	public interface IStore
	{
		/// <summary>Markiert jede ungelesene Nachricht ohne Spam als gelesen und liefert deren Anzahl.</summary>
		Task<int> MarkAllReadAsync(CancellationToken cancellationToken);
	}

	public sealed class TableStore(TableServiceClient tableServiceClient) : IStore
	{
		public async Task<int> MarkAllReadAsync(CancellationToken cancellationToken)
		{
			TableClient tableClient = tableServiceClient.GetTableClient("messages");
			int marked = 0;
			// Ältere Zeilen haben IsSpam/IsRead nicht, ein Tabellenfilter träfe sie nicht; deshalb wird hier geprüft.
			await foreach (TableEntity row in tableClient.QueryAsync<TableEntity>(select: ["IsSpam", "IsRead"], cancellationToken: cancellationToken).ConfigureAwait(false))
			{
				if (row.GetBoolean("IsSpam").GetValueOrDefault() || row.GetBoolean("IsRead").GetValueOrDefault()) continue;

				TableEntity update = new(row.PartitionKey, row.RowKey) { ["IsRead"] = true };
				await tableClient.UpdateEntityAsync(update, ETag.All, TableUpdateMode.Merge, cancellationToken).ConfigureAwait(false);
				marked++;
			}
			return marked;
		}
	}

	public sealed class Handler(IStore store)
	{
		public async Task<Result> HandleAsync(CancellationToken cancellationToken)
			=> new(await store.MarkAllReadAsync(cancellationToken).ConfigureAwait(false));
	}
}
