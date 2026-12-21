using System.Net;
using DashboardApi.Features.Gutscheine;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Abrechnung;

public sealed class SetGutscheinBarentnahme(SetGutscheinBarentnahme.Handler handler, ILogger<SetGutscheinBarentnahme> logger)
{
	[Function("set-gutschein-barentnahme")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "gutscheine/{gutscheinnummer}/barentnahme")] HttpRequestData req,
		string gutscheinnummer)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<KassenVerknuepfungCommand>(req, "set-gutschein-barentnahme", logger).ConfigureAwait(false);
		if (invalid is not null) return invalid;
		if (payload is null)
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Bitte eine Verknüpfung angeben.").ConfigureAwait(false);
		var (result, error) = await handler.HandleAsync(gutscheinnummer, payload, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
			return await ProblemDetailsResponses.CreateAsync(req, error == Handler.NichtGefunden ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest,
				error == Handler.NichtGefunden ? "Not Found" : "Bad Request", error).ConfigureAwait(false);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	public sealed class Handler(KassenVerknuepfungen kasse, IGutscheinStore gutscheine)
	{
		internal const string NichtGefunden = "Der Gutschein wurde nicht gefunden.";

		public async Task<(EintragResult? Result, string? Error)> HandleAsync(string nummer,
			KassenVerknuepfungCommand wunsch, CancellationToken cancellationToken)
		{
			var gutschein = await gutscheine.GetByGutscheinnummerAsync(nummer, cancellationToken).ConfigureAwait(false);
			if (gutschein is null) return (null, NichtGefunden);
			var ergebnis = await kasse.GutscheinZuordnenAsync(gutschein, wunsch, cancellationToken).ConfigureAwait(false);
			if (!ergebnis.Erfolg) return (null, ergebnis.Meldung);
			var verbindung = ergebnis.Entity!;
			return (AbrechnungProjektion.VonGutschein(gutschein.Gutscheinnummer, GutscheinDates.ToDay(gutschein.Kaufdatum), gutschein.Betrag,
				gutschein.VerkauftAn, verbindung.GegenbuchungId, verbindung.PrivatPerson), null);
		}
	}
}
