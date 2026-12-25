using System.Net;
using DashboardApi.Shared;
using dashboard_api.shared.entities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Abrechnung;

public sealed class KategorieVorschlag
{
	private readonly Handler _handler;
	private readonly ILogger<KategorieVorschlag> _logger;

	public KategorieVorschlag(Handler handler, ILogger<KategorieVorschlag> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("kategorie-vorschlag")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = "abrechnung/kategorie-vorschlag")] HttpRequestData req)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<Command>(req, "kategorie-vorschlag", _logger).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		if (payload is null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Eine Bezeichnung muss angegeben werden.").ConfigureAwait(false);
		}

		Result result = await _handler.HandleAsync(payload, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	public sealed record Command(string? Bezeichnung);

	public sealed record Result(string? Kategorie, double Wahrscheinlichkeit);

	/// <summary>
	/// Schlägt die Kategorie einer Ausgabe vor. An das Modell gehen nur die Bezeichnung sowie die bisherigen
	/// Kategorien mit Beispiel-Bezeichnungen, nie Personenfelder.
	/// </summary>
	public sealed class Handler(IAbrechnungStore store, DecisionClient client, ILogger<Handler> logger)
	{
		private const int MaxBeispiele = 3;

		private static readonly Result KeinVorschlag = new(null, 0);

		public async Task<Result> HandleAsync(Command command, CancellationToken cancellationToken)
		{
			string? bezeichnung = command.Bezeichnung?.Trim();
			if (string.IsNullOrEmpty(bezeichnung))
			{
				return KeinVorschlag;
			}

			Dictionary<string, string> optionen = Kategorien(await store.GetAllAsync(cancellationToken).ConfigureAwait(false));
			if (optionen.Count == 0)
			{
				return KeinVorschlag;
			}

			// Eine echte Kategorie darf so heißen wie die Ausweich-Option; dann weicht die Option aus.
			string keine = "Keine davon";
			while (optionen.ContainsKey(keine))
			{
				keine += " (unpassend)";
			}
			optionen.Add(keine, "Keine der anderen Kategorien passt.");

			try
			{
				var antwort = await client.WaehleAsync(
					bezeichnung,
					"In welche Kategorie des Kassenbuchs gehört die Ausgabe mit dieser Bezeichnung?",
					optionen,
					cancellationToken).ConfigureAwait(false);
				return antwort is { } wahl && wahl.Wahl != keine && optionen.ContainsKey(wahl.Wahl)
					? new Result(wahl.Wahl, wahl.Wahrscheinlichkeit)
					: KeinVorschlag;
			}
			catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
			{
				logger.LogWarning(ex, "Kein Kategorie-Vorschlag, das Modell hat nicht geantwortet.");
				return KeinVorschlag;
			}
		}

		/// <summary>Die häufigsten Kategorien der Ausgaben, je mit den jüngsten Bezeichnungen als Beschreibung.</summary>
		private static Dictionary<string, string> Kategorien(IReadOnlyList<AbrechnungEntity> buchungen) => buchungen
			.Where(buchung => buchung.Art == "ausgabe" && !string.IsNullOrWhiteSpace(buchung.Kategorie))
			.GroupBy(buchung => buchung.Kategorie!)
			.OrderByDescending(gruppe => gruppe.Count())
			.Take(DecisionClient.MaxOptionen - 1)
			.ToDictionary(
				gruppe => gruppe.Key,
				gruppe => "Beispiele: " + string.Join("; ", gruppe
					.OrderByDescending(buchung => buchung.Datum)
					.Select(buchung => buchung.Bezeichnung)
					.Distinct()
					.Take(MaxBeispiele)));
	}
}
