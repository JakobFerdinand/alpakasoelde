using System.Net;
using System.Text.Json;
using Jobs.Features.Push;
using Jobs.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Jobs.Features.Messages;

/// <summary>
/// Meldet eine Kontaktanfrage, die <c>process-new-message</c> nach allen Wiederholungen nicht verarbeiten konnte (Queue
/// <c>new-message-poison</c>): per Push, per E-Mail mit dem vollen Text und als Fehler im Log. Jeder Kanal ist für sich
/// abgesichert, denn ein Alarm, der selbst wirft, landete in einer weiteren Poison-Queue, die niemand sieht.
/// </summary>
public sealed class AlertPoisonMessage(AlertPoisonMessage.Handler handler)
{
	[Function("alert-poison-message")]
	public Task Run([QueueTrigger(QueueNames.NewMessagePoison, Connection = EnvironmentVariables.StorageConnection)] string body, FunctionContext context)
		=> handler.HandleAsync(body, context.CancellationToken);

	public sealed class Handler(ProcessNewMessage.IMessageStore store, ProcessNewMessage.IEmailSender emailSender, IPushSender pushSender, ILogger<Handler> logger, IConfiguration configuration)
	{
		private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

		public async Task HandleAsync(string body, CancellationToken cancellationToken)
		{
			ProcessNewMessage.NewMessage? message = Parse(body);
			bool stored = await IsStoredAsync(message, cancellationToken).ConfigureAwait(false);
			logger.LogError("Contact message {Id} could not be delivered after all retries (stored: {Stored}); it waits in {Queue}.", message?.Id ?? "unreadable", stored, QueueNames.NewMessagePoison);

			string von = message is null ? string.Empty : $" von {message.Name}";
			string text = stored
				? "Push oder E-Mail sind nicht angekommen, die Anfrage steht aber im Dashboard."
				: "Die Anfrage wurde nicht gespeichert. Ihr Text steht in der E-Mail oder in der Queue new-message-poison.";
			await TryAsync("push", async () => await pushSender.SendeAnAlleAsync(new PushNachricht($"Kontaktanfrage{von} nicht zugestellt", text, "/website/messages", null), cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);

			if (message is not null && EmailSettings.Read(configuration) is var (sender, recipients))
			{
				await TryAsync("email", () => emailSender.SendAsync(sender, recipients, "Kontaktanfrage konnte nicht zugestellt werden", Plain(message), Html(message), cancellationToken)).ConfigureAwait(false);
			}
		}

		private static ProcessNewMessage.NewMessage? Parse(string body)
		{
			try
			{
				ProcessNewMessage.NewMessage? message = JsonSerializer.Deserialize<ProcessNewMessage.NewMessage>(body, JsonOptions);
				return string.IsNullOrWhiteSpace(message?.Id) ? null : message;
			}
			catch (JsonException)
			{
				return null;
			}
		}

		private async Task<bool> IsStoredAsync(ProcessNewMessage.NewMessage? message, CancellationToken cancellationToken)
		{
			if (message is null) return false;
			try
			{
				return await store.GetAsync(message.Id, cancellationToken).ConfigureAwait(false) is not null;
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Could not check whether message {Id} was stored.", message.Id);
				return false;
			}
		}

		private async Task TryAsync(string channel, Func<Task> send)
		{
			try
			{
				await send().ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogError(ex, "The {Channel} alert for an undeliverable message failed.", channel);
			}
		}

		private static string Plain(ProcessNewMessage.NewMessage message) => $"""
            Eine Kontaktanfrage über alpakasoelde.at konnte nach mehreren Versuchen nicht zugestellt werden.

            Name: {message.Name}
            E-Mail: {message.Email}
            Telefon: {message.Phone ?? "–"}
            Nachricht: {message.Message}
            """;

		private static string Html(ProcessNewMessage.NewMessage message) => $"""
            <html>
                <body>
                    <h1>Kontaktanfrage nicht zugestellt</h1>
                    <p>Eine Kontaktanfrage über alpakasoelde.at konnte nach mehreren Versuchen nicht zugestellt werden.</p>
                    <p><strong>Name:</strong> {WebUtility.HtmlEncode(message.Name)}</p>
                    <p><strong>E-Mail:</strong> {WebUtility.HtmlEncode(message.Email)}</p>
                    <p><strong>Telefon:</strong> {WebUtility.HtmlEncode(message.Phone ?? "–")}</p>
                    <p><strong>Nachricht:</strong> {WebUtility.HtmlEncode(message.Message)}</p>
                </body>
            </html>
            """;
	}
}
