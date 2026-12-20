using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Push;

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

		return await handler.HandleAsync(payload.Endpoint, req.FunctionContext.CancellationToken).ConfigureAwait(false) switch
		{
			PushErgebnis.Gesendet => req.CreateResponse(HttpStatusCode.NoContent),
			PushErgebnis.NichtEingerichtet => await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.ServiceUnavailable, "Service Unavailable", "Push-Mitteilungen sind noch nicht eingerichtet.").ConfigureAwait(false),
			PushErgebnis.Abgemeldet => await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.Gone, "Gone", "Dieses Gerät ist nicht mehr angemeldet. Bitte Mitteilungen aus- und wieder einschalten.").ConfigureAwait(false),
			_ => await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadGateway, "Bad Gateway", "Der Push-Dienst hat die Mitteilung nicht angenommen.").ConfigureAwait(false),
		};
	}

	public sealed class Handler(IPushAboStore store, IPushSender sender)
	{
		/// <summary>Schickt eine Testmitteilung nur an dieses Gerät; ein widerrufenes Abo wird dabei entfernt.</summary>
		public async Task<PushErgebnis> HandleAsync(string endpoint, CancellationToken cancellationToken)
		{
			var abo = await store.GetAsync(endpoint, cancellationToken).ConfigureAwait(false);
			if (abo is null) return PushErgebnis.Abgemeldet;

			PushErgebnis ergebnis = await sender.SendeAsync(abo, new PushNachricht("Testmitteilung", "Push funktioniert auf diesem Gerät.", "/website/messages", 0), cancellationToken).ConfigureAwait(false);
			if (ergebnis == PushErgebnis.Abgemeldet) await store.DeleteAsync(endpoint, cancellationToken).ConfigureAwait(false);
			return ergebnis;
		}
	}
}
