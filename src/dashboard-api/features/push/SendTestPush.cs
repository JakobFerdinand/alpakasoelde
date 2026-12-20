using System.Net;
using System.Text.Json;
using Azure.Storage.Queues;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Push;

/// <summary>
/// Reiht eine Testmitteilung an das fragende Gerät ein; gesendet wird vom <c>message-worker</c>, der als Einziger die
/// VAPID-Schlüssel kennt. Die Antwort heißt daher nur „angenommen“.
/// </summary>
public sealed class SendTestPush(SendTestPush.Handler handler, ILogger<SendTestPush> logger)
{
	[Function("send-test-push")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = "push/test")] HttpRequestData req)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<UnsubscribePush.EndpointRequest>(req, "send-test-push", logger, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		if (string.IsNullOrWhiteSpace(payload?.Endpoint))
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Ein Endpoint muss angegeben werden.").ConfigureAwait(false);
		}

		if (!await handler.HandleAsync(payload.Endpoint, req.FunctionContext.CancellationToken).ConfigureAwait(false))
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.Gone, "Gone", "Dieses Gerät ist nicht mehr angemeldet. Bitte Mitteilungen aus- und wieder einschalten.").ConfigureAwait(false);
		}

		return req.CreateResponse(HttpStatusCode.Accepted);
	}

	/// <summary>Vertrag mit dem <c>message-worker</c> (Queue <c>test-push</c>): dieselben JSON-Namen wie dort.</summary>
	public sealed record TestPushRequest(string RowKey);

	public interface IPushTestQueue
	{
		Task EnqueueAsync(TestPushRequest request, CancellationToken cancellationToken);
	}

	public sealed class Handler(IPushAboStore store, IPushTestQueue queue)
	{
		/// <summary>Reiht die Testmitteilung ein; <c>false</c>, wenn das Gerät nicht (mehr) angemeldet ist.</summary>
		public async Task<bool> HandleAsync(string endpoint, CancellationToken cancellationToken)
		{
			if (await store.GetAsync(endpoint, cancellationToken).ConfigureAwait(false) is null) return false;

			await queue.EnqueueAsync(new TestPushRequest(PushAbos.RowKeyFor(endpoint)), cancellationToken).ConfigureAwait(false);
			return true;
		}
	}
}

public sealed class StoragePushTestQueue(QueueServiceClient queueServiceClient) : SendTestPush.IPushTestQueue
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	public async Task EnqueueAsync(SendTestPush.TestPushRequest request, CancellationToken cancellationToken)
	{
		QueueClient queue = queueServiceClient.GetQueueClient("test-push");
		await queue.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
		await queue.SendMessageAsync(JsonSerializer.Serialize(request, JsonOptions), cancellationToken).ConfigureAwait(false);
	}
}
