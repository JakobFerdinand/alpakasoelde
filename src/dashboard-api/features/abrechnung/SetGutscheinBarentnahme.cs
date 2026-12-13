using System.Net;
using dashboard_api.shared.entities;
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

	public sealed class Handler(IAbrechnungStore store, IGutscheinStore gutscheine)
	{
		internal const string NichtGefunden = "Der Gutschein wurde nicht gefunden.";

		public async Task<(EintragResult? Result, string? Error)> HandleAsync(string nummer,
			KassenVerknuepfungCommand wunsch, CancellationToken cancellationToken)
		{
			var gutschein = await gutscheine.GetByGutscheinnummerAsync(nummer, cancellationToken).ConfigureAwait(false);
			if (gutschein is null) return (null, NichtGefunden);
			string id = $"g:{gutschein.Gutscheinnummer}";
			var bestand = await store.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
			// Der eindeutige Anker liegt mit der Barentnahme in derselben Table-Partition.
			// So sind auch konkurrierende Zuordnungen verschiedener vorhandener Entnahmen atomisch.
			var anker = new AbrechnungEntity
			{
				RowKey = id,
				GutscheinNummer = gutschein.Gutscheinnummer,
				Art = AbrechnungValidierung.ArtEinnahme,
				Datum = GutscheinDates.ToDay(gutschein.Kaufdatum),
				Bezeichnung = "Gutschein",
				Betrag = gutschein.Betrag,
				Einzelpreis = gutschein.Betrag,
				ETag = bestand?.ETag ?? default,
			};
			if (bestand is not null || !wunsch.Loesen)
			{
				string? fehler = await KassenVerknuepfungen.SpeichernAsync(store, anker, bestand, wunsch, cancellationToken).ConfigureAwait(false);
				if (fehler is not null) return (null, fehler);
			}
			return (AbrechnungProjektion.VonGutschein(gutschein.Gutscheinnummer, anker.Datum, gutschein.Betrag,
				gutschein.VerkauftAn, anker.GegenbuchungId, anker.PrivatPerson), null);
		}
	}
}
