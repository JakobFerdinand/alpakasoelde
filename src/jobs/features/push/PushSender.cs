using System.Net;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Jobs.Shared;
using jobs.shared.entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Jobs.Features.Push;

/// <summary>
/// Inhalt einer Push-Mitteilung; <paramref name="Ungelesen"/> setzt das Badge am Homescreen-Icon. <c>null</c> lässt das Badge
/// unverändert, <c>0</c> löscht es.
/// </summary>
public sealed record PushNachricht(string Titel, string Text, string Url, int? Ungelesen);

public enum PushErgebnis
{
	Gesendet,
	NichtEingerichtet,
	Abgemeldet,
	Fehlgeschlagen,
}

public interface IPushSender
{
	/// <summary>
	/// Schickt an alle Abos; ein widerrufenes Abo wird entfernt. <see cref="PushErgebnis.Gesendet"/> heißt: jedes Gerät hat die
	/// Mitteilung bekommen oder es gibt keins. <see cref="PushErgebnis.Fehlgeschlagen"/> heißt: mindestens ein Push-Dienst hat
	/// sie nicht angenommen. <see cref="PushErgebnis.NichtEingerichtet"/> heißt: es fehlen die VAPID-Einstellungen.
	/// </summary>
	Task<PushErgebnis> SendeAnAlleAsync(PushNachricht nachricht, CancellationToken cancellationToken);

	/// <summary>Schickt an ein einzelnes Gerät (Testmitteilung); ein widerrufenes Abo wird entfernt.</summary>
	Task<PushErgebnis> SendeAnAboAsync(string rowKey, PushNachricht nachricht, CancellationToken cancellationToken);
}

public interface IPushAboStore
{
	Task<IReadOnlyList<PushAboEntity>> ListAsync(CancellationToken cancellationToken);

	Task<PushAboEntity?> GetAsync(string rowKey, CancellationToken cancellationToken);

	/// <summary>Löscht das Abo; ein fehlendes Abo ist kein Fehler.</summary>
	Task DeleteAsync(string rowKey, CancellationToken cancellationToken);
}

public sealed class TablePushAboStore(TableServiceClient tableServiceClient) : IPushAboStore
{
	private const string Partition = "PushPartition";

	public async Task<IReadOnlyList<PushAboEntity>> ListAsync(CancellationToken cancellationToken)
	{
		List<PushAboEntity> abos = [];
		try
		{
			await foreach (PushAboEntity abo in tableServiceClient.GetTableClient("pushabos").QueryAsync<PushAboEntity>(cancellationToken: cancellationToken).ConfigureAwait(false))
			{
				abos.Add(abo);
			}
		}
		catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
		{
			// Noch niemand angemeldet: die Tabelle entsteht erst beim ersten Abo.
		}
		return abos;
	}

	public async Task<PushAboEntity?> GetAsync(string rowKey, CancellationToken cancellationToken)
	{
		try
		{
			var result = await tableServiceClient.GetTableClient("pushabos").GetEntityIfExistsAsync<PushAboEntity>(Partition, rowKey, cancellationToken: cancellationToken).ConfigureAwait(false);
			return result.HasValue ? result.Value : null;
		}
		catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
		{
			return null;
		}
	}

	public async Task DeleteAsync(string rowKey, CancellationToken cancellationToken)
	{
		try
		{
			await tableServiceClient.GetTableClient("pushabos").DeleteEntityAsync(Partition, rowKey, ETag.All, cancellationToken).ConfigureAwait(false);
		}
		catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
		{
		}
	}
}

public sealed class WebPushSender(HttpClient httpClient, IPushAboStore store, IConfiguration configuration, ILogger<WebPushSender> logger) : IPushSender
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

	public async Task<PushErgebnis> SendeAnAlleAsync(PushNachricht nachricht, CancellationToken cancellationToken)
	{
		if (ReadVapid() is null)
		{
			logger.LogInformation("VAPID settings are not configured; push notification skipped.");
			return PushErgebnis.NichtEingerichtet;
		}

		PushErgebnis gesamt = PushErgebnis.Gesendet;
		foreach (PushAboEntity abo in await store.ListAsync(cancellationToken).ConfigureAwait(false))
		{
			// Jedes Gerät bekommt seinen Versuch, auch wenn ein früheres fehlgeschlagen ist.
			if (await SendeAsync(abo, nachricht, cancellationToken).ConfigureAwait(false) == PushErgebnis.Fehlgeschlagen)
			{
				gesamt = PushErgebnis.Fehlgeschlagen;
			}
		}
		return gesamt;
	}

	public async Task<PushErgebnis> SendeAnAboAsync(string rowKey, PushNachricht nachricht, CancellationToken cancellationToken)
	{
		PushAboEntity? abo = await store.GetAsync(rowKey, cancellationToken).ConfigureAwait(false);
		return abo is null ? PushErgebnis.Abgemeldet : await SendeAsync(abo, nachricht, cancellationToken).ConfigureAwait(false);
	}

	private async Task<PushErgebnis> SendeAsync(PushAboEntity abo, PushNachricht nachricht, CancellationToken cancellationToken)
	{
		if (ReadVapid() is not var (publicKey, privateKey, subject))
		{
			return PushErgebnis.NichtEingerichtet;
		}

		byte[] payload = JsonSerializer.SerializeToUtf8Bytes(new
		{
			title = nachricht.Titel,
			body = nachricht.Text,
			url = nachricht.Url,
			unread = nachricht.Ungelesen,
		}, JsonOptions);

		string host = new Uri(abo.Endpoint).Host;
		try
		{
			using HttpRequestMessage request = WebPushProtocol.CreateRequest(abo.Endpoint, abo.P256dh, abo.Auth, payload, publicKey, privateKey, subject, DateTimeOffset.UtcNow);
			using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
			timeout.CancelAfter(RequestTimeout);
			using HttpResponseMessage response = await httpClient.SendAsync(request, timeout.Token).ConfigureAwait(false);

			if (response.IsSuccessStatusCode) return PushErgebnis.Gesendet;
			if (response.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
			{
				// Das Gerät hat das Abo widerrufen.
				await store.DeleteAsync(abo.RowKey, cancellationToken).ConfigureAwait(false);
				return PushErgebnis.Abgemeldet;
			}

			string reason = (await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false)).Trim();
			logger.LogWarning("Push to {Host} was rejected with status {Status}: {Reason}", host, (int)response.StatusCode, reason.Length > 200 ? reason[..200] : reason);
			return PushErgebnis.Fehlgeschlagen;
		}
		catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
		{
			logger.LogWarning(ex, "Push to {Host} failed.", host);
			return PushErgebnis.Fehlgeschlagen;
		}
	}

	private (string PublicKey, string PrivateKey, string Subject)? ReadVapid()
	{
		string? publicKey = configuration[EnvironmentVariables.VapidPublicKey];
		string? privateKey = configuration[EnvironmentVariables.VapidPrivateKey];
		string? subject = configuration[EnvironmentVariables.VapidSubject];
		return string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey) || string.IsNullOrWhiteSpace(subject)
			? null
			: (publicKey, privateKey, subject);
	}
}
