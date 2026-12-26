using System.Net;
using dashboard_api.shared.entities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Messages;

public sealed class GetMessages
{
	private readonly Handler _handler;
	private readonly ILogger<GetMessages> _logger;

	public GetMessages(Handler handler, ILogger<GetMessages> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("get-messages")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "messages")] HttpRequestData req)
	{
		var messages = await _handler.HandleAsync(new Query(), req.FunctionContext.CancellationToken);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(messages).ConfigureAwait(false);
		return response;
	}

	public sealed record Query;

	public sealed record DashboardMessage(string Id, string Name, string Email, string Phone, string Message, DateTimeOffset? Timestamp, bool IsSpam, bool IsRead, bool SpamUnsicher, string? Anliegen, bool Dringend);

	public sealed class Handler(IMessageStore store)
	{
		private readonly IMessageStore _store = store;

		public async Task<IReadOnlyList<DashboardMessage>> HandleAsync(Query query, CancellationToken cancellationToken)
		{
			IReadOnlyList<MessageEntity> messages = await _store.GetAllAsync(cancellationToken).ConfigureAwait(false);
			return messages
				.OrderByDescending(m => MessageRules.ReceivedAt(m) ?? DateTimeOffset.MinValue)
				.Select(m => new DashboardMessage(m.RowKey, m.Name, m.Email, m.Phone ?? string.Empty, m.Message, MessageRules.ReceivedAt(m), m.IsSpam, m.IsRead, m.SpamUnsicher, m.Anliegen, m.Dringend))
				.ToList();
		}
	}
}
