using System.Globalization;
using System.Net;
using DashboardApi.Features.Gutscheine;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace DashboardApi.Features.Abrechnung;

public sealed class GetAbrechnung
{
	private readonly Handler _handler;

	public GetAbrechnung(Handler handler)
	{
		_handler = handler;
	}

	[Function("get-abrechnung")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "abrechnung")] HttpRequestData req)
	{
		string? jahrParameter = req.Query["jahr"];

		// 'alle' liefert alle Jahre in einem Rutsch — die Hof-Übersicht leitet
		// daraus die Ereignisse ab, ohne die Jahre einzeln abzufragen.
		if (string.Equals(jahrParameter, "alle", StringComparison.Ordinal))
		{
			IReadOnlyList<EintragResult> alle = await _handler.HandleAlleAsync(req.FunctionContext.CancellationToken).ConfigureAwait(false);
			var alleAntwort = req.CreateResponse(HttpStatusCode.OK);
			await alleAntwort.WriteAsJsonAsync(alle).ConfigureAwait(false);
			return alleAntwort;
		}

		if (!int.TryParse(jahrParameter, out int jahr) || jahr is < 2000 or > 2100)
		{
			jahr = DateTimeOffset.Now.Year;
		}

		IReadOnlyList<EintragResult> eintraege = await _handler.HandleAsync(new Query(jahr), req.FunctionContext.CancellationToken).ConfigureAwait(false);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(eintraege).ConfigureAwait(false);
		return response;
	}

	public sealed record Query(int Jahr);

	public sealed class Handler(IAbrechnungStore store, IGutscheinStore gutscheinStore)
	{
		private readonly IAbrechnungStore _store = store;
		private readonly IGutscheinStore _gutscheinStore = gutscheinStore;

		/// <summary>
		/// Eine klare Ein/Ausgaben-Rechnung für ein Jahr: eigene Buchungen —
		/// Ereignisse sind darunter eigene Ausgaben mit Tierbezug — plus die
		/// verknüpften verkauften Gutscheine als Einnahmen (zum Kaufdatum).
		/// </summary>
		public async Task<IReadOnlyList<EintragResult>> HandleAsync(Query query, CancellationToken cancellationToken)
		{
			// Die Datumsspalte ist immer 'yyyy-MM-dd', deshalb genügt der Stringvergleich.
			string start = $"{query.Jahr:D4}-01-01";
			string ende = $"{query.Jahr + 1:D4}-01-01";

			return (await HandleAlleAsync(cancellationToken).ConfigureAwait(false))
				.Where(eintrag => string.CompareOrdinal(eintrag.Datum, start) >= 0 && string.CompareOrdinal(eintrag.Datum, ende) < 0)
				.ToList();
		}

		/// <summary>Alle Jahre, die in den Quellen Positionen haben, neueste zuerst.</summary>
		internal async Task<IReadOnlyList<int>> HandleJahreAsync(CancellationToken cancellationToken) =>
			[
				.. (await HandleAlleAsync(cancellationToken).ConfigureAwait(false))
					.Select(eintrag => eintrag.Datum.Length >= 4
						? int.Parse(eintrag.Datum.AsSpan(0, 4), CultureInfo.InvariantCulture)
						: 0)
					.Where(jahr => jahr > 0)
					.Distinct()
					.OrderByDescending(jahr => jahr),
			];

		/// <summary>
		/// Alle Positionen aller Jahre, gemischt aus den Quellen; die Jahresansicht filtert davon.
		/// Der Assistent liest über diese Methode, damit die Mischlogik nur hier existiert.
		/// </summary>
		internal async Task<IReadOnlyList<EintragResult>> HandleAlleAsync(CancellationToken cancellationToken)
		{
			List<EintragResult> eintraege = [];
			var buchungen = await _store.GetAllAsync(cancellationToken).ConfigureAwait(false);
			var anker = buchungen.Where(buchung => buchung.GutscheinNummer is not null)
				.ToDictionary(buchung => buchung.RowKey, StringComparer.Ordinal);

			eintraege.AddRange(
				buchungen.Where(buchung => buchung.GutscheinNummer is null)
				.Select(AbrechnungProjektion.VonBuchung));

			eintraege.AddRange(
				(await _gutscheinStore.GetAllAsync(cancellationToken).ConfigureAwait(false))
				.Select(gutschein =>
				{
					anker.TryGetValue($"g:{gutschein.Gutscheinnummer}", out var verbindung);
					return AbrechnungProjektion.VonGutschein(gutschein.Gutscheinnummer, GutscheinDates.ToDay(gutschein.Kaufdatum),
						gutschein.Betrag, gutschein.VerkauftAn, verbindung?.GegenbuchungId, verbindung?.PrivatPerson);
				}));

			return [.. eintraege.OrderBy(eintrag => eintrag.Datum).ThenBy(eintrag => eintrag.Art, StringComparer.Ordinal).ThenBy(eintrag => eintrag.Bezeichnung, StringComparer.Ordinal)];
		}
	}
}
