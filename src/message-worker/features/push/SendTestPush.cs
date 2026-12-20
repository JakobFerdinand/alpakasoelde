using System.Text.Json;
using MessageWorker.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace MessageWorker.Features.Push;

/// <summary>Testmitteilung an ein Gerät; das Dashboard reiht sie ein, weil nur der Worker die VAPID-Schlüssel kennt.</summary>
public sealed class SendTestPush(SendTestPush.Handler handler)
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	[Function("send-test-push")]
	public Task Run([QueueTrigger(QueueNames.TestPush, Connection = EnvironmentVariables.StorageConnection)] string body, FunctionContext context)
	{
		TestPushRequest request = JsonSerializer.Deserialize<TestPushRequest>(body, JsonOptions)
			?? throw new InvalidDataException("The test push queue message is empty.");
		return handler.HandleAsync(request, context.CancellationToken);
	}

	/// <summary>Der RowKey des Abos in <c>pushabos</c> (SHA-256 des Endpoints).</summary>
	public sealed record TestPushRequest(string RowKey);

	public sealed class Handler(IPushSender sender, ILogger<Handler> logger)
	{
		public async Task<PushErgebnis> HandleAsync(TestPushRequest request, CancellationToken cancellationToken)
		{
			PushErgebnis result = await sender.SendeAnAboAsync(request.RowKey, new PushNachricht("Testmitteilung", "Push funktioniert auf diesem Gerät.", "/website/messages", 0), cancellationToken).ConfigureAwait(false);
			if (result != PushErgebnis.Gesendet)
			{
				logger.LogWarning("Test push to subscription {RowKey} ended with {Result}.", request.RowKey, result);
			}
			return result;
		}
	}
}
