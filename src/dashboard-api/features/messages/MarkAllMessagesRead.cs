using System.Net;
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

	public sealed class Handler(IMessageStore store)
	{
		public async Task<Result> HandleAsync(CancellationToken cancellationToken)
		{
			var messages = await store.GetAllAsync(cancellationToken).ConfigureAwait(false);
			int marked = 0;
			foreach (var message in messages.Where(MessageRules.IsUnread))
			{
				// Inzwischen gelöschte Nachrichten zählen nicht mit.
				if (await store.SetReadAsync(message.RowKey, true, cancellationToken).ConfigureAwait(false)) marked++;
			}
			return new Result(marked);
		}
	}
}
