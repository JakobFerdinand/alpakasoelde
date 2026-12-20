using System.Net;
using System.Text.Json;
using dashboard_api.shared.entities;
using DashboardApi.Shared;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Push;

/// <summary>Inhalt einer Push-Mitteilung; <paramref name="Ungelesen"/> setzt das Badge am Homescreen-Icon.</summary>
public sealed record PushNachricht(string Titel, string Text, string Url, int Ungelesen);

public enum PushErgebnis
{
	Gesendet,
	NichtEingerichtet,
	Abgemeldet,
	Fehlgeschlagen,
}

public interface IPushSender
{
	Task<PushErgebnis> SendeAsync(PushAboEntity abo, PushNachricht nachricht, CancellationToken cancellationToken);
}

public static class VapidSettings
{
	public static (string PublicKey, string PrivateKey, string Subject)? Read(IConfiguration configuration)
	{
		string? publicKey = configuration[EnvironmentVariables.VapidPublicKey];
		string? privateKey = configuration[EnvironmentVariables.VapidPrivateKey];
		string? subject = configuration[EnvironmentVariables.VapidSubject];
		return string.IsNullOrWhiteSpace(publicKey) || string.IsNullOrWhiteSpace(privateKey) || string.IsNullOrWhiteSpace(subject)
			? null
			: (publicKey, privateKey, subject);
	}
}

public sealed class WebPushSender(HttpClient httpClient, IConfiguration configuration, ILogger<WebPushSender> logger) : IPushSender
{
	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(8);

	public async Task<PushErgebnis> SendeAsync(PushAboEntity abo, PushNachricht nachricht, CancellationToken cancellationToken)
	{
		if (VapidSettings.Read(configuration) is not var (publicKey, privateKey, subject))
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
			if (response.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound) return PushErgebnis.Abgemeldet;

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
}
