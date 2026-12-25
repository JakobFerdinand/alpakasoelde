using System.Net;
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

	public sealed class Handler(IMessageStore store)
	{
		public Task<bool> HandleAsync(Command command, CancellationToken cancellationToken)
			=> store.SetReadAsync(command.RowKey, command.Read, cancellationToken);
	}
}
