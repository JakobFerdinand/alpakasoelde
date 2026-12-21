using System.Net;
using System.Text.Json;
using Azure;
using Azure.Communication.Email;
using Azure.Data.Tables;
using MessageWorker.Features.Push;
using MessageWorker.Shared;
using message_worker.shared.entities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MessageWorker.Features.Messages;

/// <summary>
/// Verarbeitet eine Kontaktanfrage aus der Queue <c>new-message</c>: Spam prüfen, speichern, Push und E-Mail senden.
/// Die Queue liefert mindestens einmal; deshalb ist jeder Schritt wiederholbar (gleiche Id = gleiche Zeile, Push und E-Mail
/// je einmal dank <c>PushSent</c>/<c>EmailSent</c>). Scheitert ein Kanal, wirft der Handler erst nach dem anderen Kanal, damit
/// die Queue wiederholt und der Rest nicht doppelt rausgeht.
/// </summary>
public sealed class ProcessNewMessage(ProcessNewMessage.Handler handler)
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	[Function("process-new-message")]
	public Task Run([QueueTrigger(QueueNames.NewMessage, Connection = EnvironmentVariables.StorageConnection)] string body, FunctionContext context)
	{
		// Eine unlesbare Nachricht wirft und landet nach den Wiederholungen in der Poison-Queue, statt still zu verschwinden.
		NewMessage message = JsonSerializer.Deserialize<NewMessage>(body, JsonOptions)
			?? throw new InvalidDataException("The queue message is empty.");
		if (string.IsNullOrWhiteSpace(message.Id)) throw new InvalidDataException("The queue message has no id.");
		return handler.HandleAsync(message, context.CancellationToken);
	}

	/// <summary>Vertrag mit <c>website-api</c> (Feature <c>messages/SendMessage</c>): dieselben JSON-Namen.</summary>
	public sealed record NewMessage(string Id, string Name, string Email, string? Phone, string Message);

	public interface IMessageStore
	{
		Task<MessageEntity?> GetAsync(string id, CancellationToken cancellationToken);

		/// <summary>Speichert die Zeile; ist die Id schon vergeben, kommt die vorhandene Zeile zurück.</summary>
		Task<MessageEntity> AddAsync(MessageEntity entity, CancellationToken cancellationToken);

		Task MarkPushSentAsync(string id, CancellationToken cancellationToken);

		Task MarkEmailSentAsync(string id, CancellationToken cancellationToken);

		/// <summary>Anzahl der ungelesenen Nachrichten ohne Spam, für das Badge in der Push-Mitteilung.</summary>
		Task<int> CountUnreadAsync(CancellationToken cancellationToken);
	}

	public interface IEmailSender
	{
		Task SendAsync(string senderEmail, IEnumerable<string> recipients, string subject, string plainText, string html, CancellationToken cancellationToken);
	}

	public sealed class TableMessageStore(TableServiceClient tableServiceClient) : IMessageStore
	{
		private const string Partition = "ContactPartition";

		private TableClient Table => tableServiceClient.GetTableClient("messages");

		public async Task<MessageEntity?> GetAsync(string id, CancellationToken cancellationToken)
			=> (await Table.GetEntityIfExistsAsync<MessageEntity>(Partition, id, cancellationToken: cancellationToken).ConfigureAwait(false)).Value;

		public async Task<MessageEntity> AddAsync(MessageEntity entity, CancellationToken cancellationToken)
		{
			try
			{
				await Table.AddEntityAsync(entity, cancellationToken).ConfigureAwait(false);
				return entity;
			}
			catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.Conflict)
			{
				return (await GetAsync(entity.RowKey, cancellationToken).ConfigureAwait(false)) ?? entity;
			}
		}

		public Task MarkPushSentAsync(string id, CancellationToken cancellationToken)
			=> Table.UpdateEntityAsync(new TableEntity(Partition, id) { ["PushSent"] = true }, ETag.All, TableUpdateMode.Merge, cancellationToken);

		public Task MarkEmailSentAsync(string id, CancellationToken cancellationToken)
			=> Table.UpdateEntityAsync(new TableEntity(Partition, id) { ["EmailSent"] = true }, ETag.All, TableUpdateMode.Merge, cancellationToken);

		public async Task<int> CountUnreadAsync(CancellationToken cancellationToken)
		{
			int unread = 0;
			// Ältere Zeilen haben IsSpam/IsRead nicht, ein Tabellenfilter träfe sie nicht; deshalb wird hier gezählt.
			await foreach (TableEntity row in Table.QueryAsync<TableEntity>(select: ["IsSpam", "IsRead"], cancellationToken: cancellationToken).ConfigureAwait(false))
			{
				if (!row.GetBoolean("IsSpam").GetValueOrDefault() && !row.GetBoolean("IsRead").GetValueOrDefault()) unread++;
			}
			return unread;
		}
	}

	public sealed class EmailSender(IConfiguration configuration) : IEmailSender
	{
		public async Task SendAsync(string senderEmail, IEnumerable<string> recipients, string subject, string plainText, string html, CancellationToken cancellationToken)
		{
			string? emailConnection = configuration[EnvironmentVariables.EmailConnection];
			EmailClient emailClient = new(emailConnection);
			EmailMessage emailMessage = new(
				senderAddress: senderEmail,
				content: new EmailContent(subject)
				{
					PlainText = plainText,
					Html = html
				},
				recipients: new EmailRecipients(bcc: [.. recipients.Select(email => new EmailAddress(email.Trim()))]));

			await emailClient.SendAsync(WaitUntil.Completed, emailMessage, cancellationToken: cancellationToken).ConfigureAwait(false);
		}
	}

	public sealed class Handler(IMessageStore store, IEmailSender emailSender, IPushSender pushSender, ISpamClassifier spamClassifier, ILogger<Handler> logger, IConfiguration configuration)
	{
		private const int PushTextMaxLength = 140;

		public async Task HandleAsync(NewMessage message, CancellationToken cancellationToken)
		{
			MessageEntity entity = await store.GetAsync(message.Id, cancellationToken).ConfigureAwait(false)
				?? await StoreAsync(message, cancellationToken).ConfigureAwait(false);

			if (entity.IsSpam)
			{
				logger.LogInformation("Message {Id} classified as spam; no notification sent.", entity.RowKey);
				return;
			}

			// Push zuerst: seine Fehler dürfen die E-Mail nicht aufhalten, und die E-Mail nicht den Push.
			bool pushFailed = false;
			if (!entity.PushSent)
			{
				PushErgebnis push = await NotifyByPushAsync(entity, cancellationToken).ConfigureAwait(false);
				if (push == PushErgebnis.Fehlgeschlagen) pushFailed = true;
				// Ohne VAPID-Einstellungen gibt es nichts zu wiederholen; ein Gerät, das gerade nicht antwortet, wird wiederholt.
				else await store.MarkPushSentAsync(entity.RowKey, cancellationToken).ConfigureAwait(false);
			}

			// Ein Fehler hier wirft: die Queue wiederholt die Nachricht, der Push geht dank PushSent nicht doppelt raus.
			if (!entity.EmailSent && await SendEmailAsync(entity, cancellationToken).ConfigureAwait(false))
			{
				await store.MarkEmailSentAsync(entity.RowKey, cancellationToken).ConfigureAwait(false);
			}

			if (pushFailed)
			{
				throw new InvalidOperationException($"Push for message {entity.RowKey} was not accepted by every device; the queue retries.");
			}
		}

		private async Task<MessageEntity> StoreAsync(NewMessage message, CancellationToken cancellationToken)
		{
			MessageEntity entity = new()
			{
				RowKey = message.Id,
				Name = message.Name,
				Email = message.Email,
				Message = message.Message,
				Phone = string.IsNullOrEmpty(message.Phone) ? null : message.Phone,
				IsSpam = await spamClassifier.IsSpamAsync(message.Name, message.Email, message.Message, cancellationToken).ConfigureAwait(false),
			};
			return await store.AddAsync(entity, cancellationToken).ConfigureAwait(false);
		}

		private async Task<PushErgebnis> NotifyByPushAsync(MessageEntity message, CancellationToken cancellationToken)
		{
			try
			{
				int unread = await store.CountUnreadAsync(cancellationToken).ConfigureAwait(false);
				string text = string.Join(' ', message.Message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
				if (text.Length > PushTextMaxLength) text = text[..PushTextMaxLength].TrimEnd() + "…";
				return await pushSender.SendeAnAlleAsync(new PushNachricht($"Neue Nachricht von {message.Name}", text, "/website/messages", unread), cancellationToken).ConfigureAwait(false);
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				logger.LogWarning(ex, "Push notification for message {Id} failed.", message.RowKey);
				return PushErgebnis.Fehlgeschlagen;
			}
		}

		/// <summary>Liefert <c>false</c>, wenn keine E-Mail-Einstellungen da sind und deshalb nichts gesendet wurde.</summary>
		private async Task<bool> SendEmailAsync(MessageEntity message, CancellationToken cancellationToken)
		{
			string? senderEmail = configuration[EnvironmentVariables.EmailSenderAddress];
			string[] receiverEmails = (configuration[EnvironmentVariables.ReceiverEmailAddresses] ?? string.Empty)
				.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (string.IsNullOrWhiteSpace(senderEmail) || receiverEmails.Length == 0)
			{
				logger.LogInformation("Email settings are not configured; no email sent for message {Id}.", message.RowKey);
				return false;
			}

			string phoneLine = string.IsNullOrEmpty(message.Phone) ? string.Empty : $"Telefon: {message.Phone}{Environment.NewLine}";
			string plainTextContent = $"""
            Neue Kontaktanfrage über alpakasoelde.at

            Name: {message.Name}
            E-Mail: {message.Email}
            {phoneLine}Nachricht: {message.Message}
            """;

			string htmlContent = $"""
            <html>
                <body>
                    <h1>Neue Kontaktanfrage über alpakasoelde.at</h1>
                    <p><strong>Name:</strong> {WebUtility.HtmlEncode(message.Name)}</p>
                    <p><strong>E-Mail:</strong> {WebUtility.HtmlEncode(message.Email)}</p>
                    {(string.IsNullOrEmpty(message.Phone) ? "" : $"<p><strong>Telefon:</strong> {WebUtility.HtmlEncode(message.Phone)}</p>")}
                    <p><strong>Nachricht:</strong> {WebUtility.HtmlEncode(message.Message)}</p>
                </body>
            </html>
            """;

			await emailSender.SendAsync(senderEmail, receiverEmails, "Neue Kontaktanfrage über alpakasoelde.at", plainTextContent, htmlContent, cancellationToken).ConfigureAwait(false);
			return true;
		}
	}
}
