using System.Net;
using dashboard_api.shared.entities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Messages;

public sealed class GetOldMessageCount
{
	private readonly Handler _handler;
	private readonly ILogger<GetOldMessageCount> _logger;

	public GetOldMessageCount(Handler handler, ILogger<GetOldMessageCount> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("get-old-message-count")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "messages/count-old")] HttpRequestData req)
	{
		Result result = await _handler.HandleAsync(new Query(MessageRules.OldAge), req.FunctionContext.CancellationToken);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	public sealed record Query(TimeSpan AgeThreshold);

	public sealed record Result(int Count);

	public sealed class Handler(IMessageStore store)
	{
		private readonly IMessageStore _store = store;

		public async Task<Result> HandleAsync(Query query, CancellationToken cancellationToken)
		{
			IReadOnlyList<MessageEntity> messages = await _store.GetAllAsync(cancellationToken).ConfigureAwait(false);
			DateTimeOffset now = DateTimeOffset.UtcNow;
			int count = messages.Count(m => MessageRules.IsOlderThan(m, query.AgeThreshold, now));
			return new Result(count);
		}
	}
}
