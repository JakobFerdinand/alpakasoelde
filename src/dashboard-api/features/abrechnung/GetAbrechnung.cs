using System.Net;
using DashboardApi.Features.Events;
using DashboardApi.Features.Gutscheine;
using Ereignisse = DashboardApi.Features.Events.Events;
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

	public sealed class Handler(IAbrechnungStore store, IGutscheinStore gutscheinStore, Ereignisse.IEventStore eventStore)
	{
		private readonly IAbrechnungStore _store = store;
		private readonly IGutscheinStore _gutscheinStore = gutscheinStore;
		private readonly Ereignisse.IEventStore _eventStore = eventStore;

		/// <summary>
		/// Eine klare Ein/Ausgaben-Rechnung für ein Jahr: eigene Buchungen plus
		/// die bestehenden Quellen — verkaufte Gutscheine als Einnahmen (zum
		/// Kaufdatum) und Alpaka-Ereignisse mit Kosten als Ausgaben. Ein
		/// Ereignis über mehrere Alpakas wird über die SharedEventId genau
		/// einmal gezählt.
		/// </summary>
		public async Task<IReadOnlyList<EintragResult>> HandleAsync(Query query, CancellationToken cancellationToken)
		{
			DateTimeOffset start = new(query.Jahr, 1, 1, 0, 0, 0, TimeSpan.Zero);
			DateTimeOffset ende = start.AddYears(1);

			List<EintragResult> eintraege = [];

			eintraege.AddRange(
				(await _store.GetAllAsync(cancellationToken).ConfigureAwait(false))
				.Where(entity => entity.Datum >= start && entity.Datum < ende)
				.Select(AbrechnungProjektion.VonBuchung));

			eintraege.AddRange(
				(await _gutscheinStore.GetAllAsync(cancellationToken).ConfigureAwait(false))
				.Where(gutschein => GutscheinDates.ToDay(gutschein.Kaufdatum) >= start && GutscheinDates.ToDay(gutschein.Kaufdatum) < ende)
				.Select(gutschein => AbrechnungProjektion.VonGutschein(gutschein.Gutscheinnummer, GutscheinDates.ToDay(gutschein.Kaufdatum), gutschein.Betrag, gutschein.VerkauftAn)));

			eintraege.AddRange(
				(await _eventStore.GetAllAsync(cancellationToken).ConfigureAwait(false))
				.Where(ereignis => ereignis.Cost is > 0 && ereignis.EventDate >= start && ereignis.EventDate < ende)
				.GroupBy(ereignis => ereignis.SharedEventId)
				.Select(gruppe => gruppe.First())
				.Select(ereignis => AbrechnungProjektion.VonEreignis(ereignis.SharedEventId, ereignis.EventType, ereignis.Comment, GutscheinDates.ToDay(ereignis.EventDate), ereignis.Cost!.Value)));

			return [.. eintraege.OrderBy(eintrag => eintrag.Datum).ThenBy(eintrag => eintrag.Art, StringComparer.Ordinal).ThenBy(eintrag => eintrag.Bezeichnung, StringComparer.Ordinal)];
		}
	}
}
