using dashboard_api.shared.entities;

namespace DashboardApi.Features.Abrechnung;

/// <summary>
/// Ein Ereignis ist eine Abrechnungs-Ausgabe mit Tierbezug (ADR 0003); Betrag 0 heißt ohne Kosten.
/// Diese Klasse ist der einzige Ort, der festlegt, was ein Ereignis ist und wie man die eines Alpakas liest.
/// </summary>
public sealed class Ereignisse(IAbrechnungStore store)
{
	/// <summary>Ereignis ist eine Ausgabe mit mindestens einer Alpaka-Id.</summary>
	public static bool IstEreignis(AbrechnungEntity buchung) =>
		IstEreignis(buchung.Art, AbrechnungProjektion.AlpakaIdListe(buchung.AlpakaIds).Count);

	public static bool IstEreignis(EintragResult eintrag) => IstEreignis(eintrag.Art, eintrag.AlpakaIds.Count);

	/// <summary>Kosten eines Ereignisses; Betrag 0 ist ein reines Ereignis ohne Kosten.</summary>
	public static double? Kosten(double betrag) => betrag == 0 ? null : betrag;

	/// <summary>Alle Ereignisse, die den Alpaka-Key nennen.</summary>
	public async Task<IReadOnlyList<AbrechnungEntity>> VonAlpakaAsync(string alpakaId, CancellationToken cancellationToken)
	{
		var alle = await store.GetAllAsync(cancellationToken).ConfigureAwait(false);
		return [.. alle.Where(buchung => IstEreignis(buchung)
			&& AbrechnungProjektion.AlpakaIdListe(buchung.AlpakaIds).Contains(alpakaId, StringComparer.OrdinalIgnoreCase))];
	}

	private static bool IstEreignis(string art, int alpakaAnzahl) =>
		alpakaAnzahl > 0 && string.Equals(art, AbrechnungValidierung.ArtAusgabe, StringComparison.OrdinalIgnoreCase);
}
