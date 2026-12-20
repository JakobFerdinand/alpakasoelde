using System.Net;
using Azure;
using Azure.Data.Tables;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Messages;

public sealed class SetMessageRead(SetMessageRead.Handler handler, ILogger<SetMessageRead> logger)
{
	[Function("set-message-read")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "messages/{rowKey}/read")] HttpRequestData req,
		string rowKey)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<ReadRequest>(req, "set-message-read", logger, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		if (payload?.Read is not bool read)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Es muss angegeben werden, ob die Nachricht gelesen ist.").ConfigureAwait(false);
		}

		if (!await handler.HandleAsync(new Command(rowKey, read), req.FunctionContext.CancellationToken).ConfigureAwait(false))
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.NotFound, "Not Found", $"Message with id '{rowKey}' was not found.").ConfigureAwait(false);
		}

		return req.CreateResponse(HttpStatusCode.NoContent);
	}

	public sealed record ReadRequest(bool? Read);

	public sealed record Command(string RowKey, bool Read);

	public interface IStore
	{
		/// <summary>Setzt nur das Lesefeld; <c>false</c>, wenn es die Nachricht nicht gibt.</summary>
		Task<bool> SetReadAsync(string rowKey, bool read, CancellationToken cancellationToken);
	}

	public sealed class TableStore(TableServiceClient tableServiceClient) : IStore
	{
		public async Task<bool> SetReadAsync(string rowKey, bool read, CancellationToken cancellationToken)
		{
			TableClient tableClient = tableServiceClient.GetTableClient("messages");
			TableEntity update = new("ContactPartition", rowKey) { ["IsRead"] = read };
			try
			{
				await tableClient.UpdateEntityAsync(update, ETag.All, TableUpdateMode.Merge, cancellationToken).ConfigureAwait(false);
				return true;
			}
			catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
			{
				return false;
			}
		}
	}

	public sealed class Handler(IStore store)
	{
		public Task<bool> HandleAsync(Command command, CancellationToken cancellationToken)
			=> store.SetReadAsync(command.RowKey, command.Read, cancellationToken);
	}
}
