using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Abrechnung;

public sealed class SetSammelVerknuepfung(SetSammelVerknuepfung.Handler handler, ILogger<SetSammelVerknuepfung> logger)
{
	[Function("set-sammel-verknuepfung")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "abrechnung/{id}/sammelverknuepfung")] HttpRequestData req,
		string id)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<Command>(req, "set-sammel-verknuepfung", logger).ConfigureAwait(false);
		if (invalid is not null) return invalid;
		if (payload?.BuchungIds is null)
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Bitte die zu verknüpfenden Buchungen angeben.").ConfigureAwait(false);
		var (result, error) = await handler.HandleAsync(id, payload, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
		{
			bool notFound = error == Handler.NichtGefunden;
			return await ProblemDetailsResponses.CreateAsync(req, notFound ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest,
				notFound ? "Not Found" : "Bad Request", error).ConfigureAwait(false);
		}
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	/// <summary>Die vollständige neue Liste; leer löst alle Verknüpfungen der Kassenbewegung.</summary>
	public sealed record Command(List<string>? BuchungIds);

	public sealed class Handler(KassenVerknuepfungen kasse)
	{
		internal const string NichtGefunden = "Die Buchung wurde nicht gefunden.";

		public async Task<(EintragResult? Result, string? Error)> HandleAsync(string id, Command command, CancellationToken cancellationToken)
		{
			var ergebnis = await kasse.SammelZuordnenAsync(id, command.BuchungIds ?? [], cancellationToken).ConfigureAwait(false);
			if (ergebnis.Status == VerknuepfungsStatus.NichtGefunden) return (null, NichtGefunden);
			if (!ergebnis.Erfolg) return (null, ergebnis.Meldung);
			return (AbrechnungProjektion.VonBuchung(ergebnis.Entity!, await kasse.PersonenAsync(cancellationToken).ConfigureAwait(false)), null);
		}
	}
}
