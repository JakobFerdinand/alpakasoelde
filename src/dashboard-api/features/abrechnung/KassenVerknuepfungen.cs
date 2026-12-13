using Azure;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Abrechnung;

/// <summary>Eine Einnahme/Barentnahme oder Ausgabe/Bareinlage wird stets gemeinsam gespeichert.</summary>
internal static class KassenVerknuepfungen
{
	internal const string Konflikt = "Eine Buchung wurde zwischenzeitlich geändert oder bereits verknüpft. Bitte neu laden.";
	internal const string ErstLoesen = "Bitte zuerst die Verknüpfung lösen. Beide Buchungen bleiben dabei erhalten.";
	internal const string GegenbuchungBearbeiten = "Betrag und Person bitte über die verknüpfte Einnahme oder Ausgabe ändern.";

	internal static string? KassenArt(string art) => art switch
	{
		AbrechnungValidierung.ArtAusgabe => AbrechnungValidierung.ArtBareinlage,
		AbrechnungValidierung.ArtEinnahme => AbrechnungValidierung.ArtBarentnahme,
		_ => null,
	};

	internal static async Task<string?> SpeichernAsync(IAbrechnungStore store, AbrechnungEntity entity,
		AbrechnungEntity? bestand, KassenVerknuepfungCommand? wunsch, CancellationToken cancellationToken)
	{
		try
		{
			AbrechnungEntity? partner = null;
			bool partnerNeu = false;
			if (bestand?.GegenbuchungId is { } gegenId)
			{
				partner = await store.GetByIdAsync(gegenId, cancellationToken).ConfigureAwait(false);
				if (partner is null || partner.GegenbuchungId != bestand.RowKey) return Konflikt;
				partner = partner.Kopie();
				if (wunsch?.Loesen == true)
				{
					partner.GegenbuchungId = null;
					partner.PrivatPerson = null;
				}
				else
				{
					if (wunsch?.BuchungId is { Length: > 0 } id && id != partner.RowKey) return ErstLoesen;
					entity.GegenbuchungId = partner.RowKey;
					if (KassenArt(bestand.Art) is null)
					{
						// Die Kassenbewegung darf weiter eigene Notiz, Bezeichnung und Datum haben.
						if (wunsch is not null || entity.Art != bestand.Art || entity.Betrag != partner.Betrag
							|| entity.Person != partner.PrivatPerson) return GegenbuchungBearbeiten;
					}
					else
					{
						if (KassenArt(entity.Art) != partner.Art) return ErstLoesen;
						string? person = wunsch?.Person?.Trim() ?? bestand.PrivatPerson;
						string? fehler = Pruefe(entity, person);
						if (fehler is not null) return fehler;
						entity.PrivatPerson = person;
						partner.Person = person;
						partner.Betrag = entity.Betrag;
						partner.Einzelpreis = entity.Betrag;
					}
				}
			}
			else if (wunsch is not null && !wunsch.Loesen)
			{
				string? person = wunsch.Person?.Trim();
				string? fehler = Pruefe(entity, person);
				if (fehler is not null) return fehler;
				string kassenArt = KassenArt(entity.Art)!;
				if (!string.IsNullOrWhiteSpace(wunsch.BuchungId))
				{
					partner = await store.GetByIdAsync(wunsch.BuchungId.Trim(), cancellationToken).ConfigureAwait(false);
					if (partner is null) return "Die ausgewählte Kassenbewegung wurde nicht gefunden.";
					if (partner.RowKey == entity.RowKey || partner.Art != kassenArt)
						return "Die Kassenbewegung passt nicht zur Buchungsart.";
					if (partner.GegenbuchungId is not null) return Konflikt;
					if (partner.Betrag != entity.Betrag) return "Die verknüpften Buchungen müssen denselben Betrag haben.";
					if (KassenPersonen.FuerBestand(partner.Art, partner.Person) != person)
						return "Die ausgewählte Kassenbewegung gehört einer anderen Person.";
					partner = partner.Kopie();
					partner.Person = person;
				}
				else
				{
					partner = new AbrechnungEntity
					{
						Art = kassenArt,
						Datum = entity.Datum,
						Bezeichnung = kassenArt == AbrechnungValidierung.ArtBareinlage ? "Bareinlage" : "Barentnahme",
						Person = person,
						Betrag = entity.Betrag,
						Einzelpreis = entity.Betrag,
					};
					partnerNeu = true;
				}
				entity.GegenbuchungId = partner.RowKey;
				entity.PrivatPerson = person;
				partner.GegenbuchungId = entity.RowKey;
			}

			if (partner is null)
			{
				if (bestand is null) await store.AddAsync(entity, cancellationToken).ConfigureAwait(false);
				else await store.UpdateAsync(entity, cancellationToken).ConfigureAwait(false);
			}
			else
			{
				await store.SchreibeGemeinsamAsync([
					new(entity, bestand is null ? AbrechnungSchreibart.Anlegen : AbrechnungSchreibart.Aendern),
					new(partner, partnerNeu ? AbrechnungSchreibart.Anlegen : AbrechnungSchreibart.Aendern),
				], cancellationToken).ConfigureAwait(false);
			}
			return null;
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 409 or 412)
		{
			return Konflikt;
		}
	}

	private static string? Pruefe(AbrechnungEntity entity, string? person)
	{
		if (KassenArt(entity.Art) is null) return "Nur Einnahmen und Ausgaben können eine Kassenbewegung zuordnen.";
		if (!KassenPersonen.IstGueltig(person)) return KassenPersonen.AuswahlFehler;
		if (!entity.Bezahlt) return "Eine offene Einnahme kann noch nicht mit einer Barentnahme verknüpft werden.";
		if (!double.IsFinite(entity.Betrag) || entity.Betrag <= 0) return "Für eine Verknüpfung muss der Betrag größer als 0 sein.";
		return null;
	}
}
