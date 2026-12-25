using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace DashboardApi.Features.Messages;

public sealed class GetUnreadMessageCount(GetUnreadMessageCount.Handler handler)
{
	[Function("get-unread-message-count")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "messages/unread-count")] HttpRequestData req)
	{
		Result result = await handler.HandleAsync(req.FunctionContext.CancellationToken);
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
			return new Result(messages.Count(MessageRules.IsUnread));
		}
	}
}
