using System.Net;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using website_api.shared.entities;

namespace WebsiteApi.Shared;

/// <summary>Inhalt einer Push-Mitteilung; <paramref name="Ungelesen"/> setzt das Badge am Homescreen-Icon.</summary>
public sealed record PushNachricht(string Titel, string Text, string Url, int Ungelesen);

public interface IPushSender
{
	/// <summary>Schickt an alle Abos. Ohne VAPID-Einstellungen oder ohne Abos passiert nichts.</summary>
	Task SendeAnAlleAsync(PushNachricht nachricht, CancellationToken cancellationToken);
}

public sealed class WebPushSender(HttpClient httpClient, TableServiceClient tableServiceClient, IConfiguration configuration, ILogger<WebPushSender> logger) : IPushSender
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

	public async Task SendeAnAlleAsync(PushNachricht nachricht, CancellationToken cancellationToken)
	{
		string? publicKey = configuration[EnvironmentVariables.VapidPublicKey];
		string? privateKey = configuration[EnvironmentVariables.VapidPrivateKey];
		string? subject = configuration[EnvironmentVariables.VapidSubject];
		if (string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey) || string.IsNullOrWhiteSpace(subject))
		{
			logger.LogInformation("VAPID settings are not configured; push notification skipped.");
			return;
		}

		TableClient table = tableServiceClient.GetTableClient("pushabos");
		List<PushAboEntity> abos = [];
		try
		{
			await foreach (PushAboEntity abo in table.QueryAsync<PushAboEntity>(cancellationToken: cancellationToken).ConfigureAwait(false))
			{
				abos.Add(abo);
			}
		}
		catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
		{
			return; // Noch niemand angemeldet: die Tabelle entsteht erst beim ersten Abo.
		}

		if (abos.Count == 0) return;

		byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new
		{
			title = nachricht.Titel,
			body = nachricht.Text,
			url = nachricht.Url,
			unread = nachricht.Ungelesen,
		}, JsonOptions);

		foreach (PushAboEntity abo in abos)
		{
			string host = new Uri(abo.Endpoint).Host;
			try
			{
				using HttpRequestMessage request = WebPushProtocol.CreateRequest(abo.Endpoint, abo.P256dh, abo.Auth, payload, publicKey, privateKey, subject, DateTimeOffset.UtcNow);
				using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				timeout.CancelAfter(RequestTimeout);
				using HttpResponseMessage response = await httpClient.SendAsync(request, timeout.Token).ConfigureAwait(false);

				if (response.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
				{
					// Das Gerät hat das Abo widerrufen.
					await table.DeleteEntityAsync(abo.PartitionKey, abo.RowKey, ETag.All, cancellationToken).ConfigureAwait(false);
				}
				else if (!response.IsSuccessStatusCode)
				{
					string reason = (await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false)).Trim();
					logger.LogWarning("Push to {Host} was rejected with status {Status}: {Reason}", host, (int)response.StatusCode, reason.Length > 200 ? reason[..200] : reason);
				}
			}
			catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
			{
				logger.LogWarning(ex, "Push to {Host} failed.", host);
			}
		}
	}
}
