using Azure;
using dashboard_api.shared.entities;
using DashboardApi.Features.Gutscheine;
using DashboardApi.Features.Personen;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Abrechnung;

public enum VerknuepfungsStatus { Gespeichert, Geloescht, NichtGefunden, Abgelehnt, Konflikt }

/// <summary>Ausgang eines Schreibvorgangs: <see cref="Meldung"/> ist bei Abgelehnt und Konflikt die Antwort an die Bedienerin.</summary>
public sealed record VerknuepfungsErgebnis(VerknuepfungsStatus Status, AbrechnungEntity? Entity = null, string? Meldung = null)
{
	public bool Erfolg => Status is VerknuepfungsStatus.Gespeichert or VerknuepfungsStatus.Geloescht;

	internal static VerknuepfungsErgebnis Gespeichert(AbrechnungEntity entity) => new(VerknuepfungsStatus.Gespeichert, entity);
	internal static VerknuepfungsErgebnis Abgelehnt(string meldung) => new(VerknuepfungsStatus.Abgelehnt, null, meldung);
	internal static readonly VerknuepfungsErgebnis NichtGefunden = new(VerknuepfungsStatus.NichtGefunden);
	internal static readonly VerknuepfungsErgebnis Geloescht = new(VerknuepfungsStatus.Geloescht);
	internal static readonly VerknuepfungsErgebnis Konflikt = new(VerknuepfungsStatus.Konflikt, null, KassenVerknuepfungen.KonfliktMeldung);
}

/// <summary>Zuordnung eines Gutscheins zu seiner Barentnahme, wie sie die Leseprojektion braucht.</summary>
public sealed record GutscheinVerbindung(string? BarentnahmeId, string? PrivatPerson);

/// <summary>Alle Geldbuchungen sowie die Barentnahme-Zuordnungen der Gutscheine, getrennt nach Gutscheinnummer.</summary>
public sealed record Kassenbestand(IReadOnlyList<AbrechnungEntity> Buchungen, IReadOnlyDictionary<string, GutscheinVerbindung> Gutscheine, IReadOnlyList<string> Personen)
{
	public GutscheinVerbindung? VerbindungFuer(string gutscheinnummer) => Gutscheine.GetValueOrDefault(gutscheinnummer);
}

/// <summary>
/// Hält die Verknüpfung Einnahme/Barentnahme und Ausgabe/Bareinlage zusammen (eine Kassenbewegung für eine oder mehrere Buchungen): Anlegen, Ändern, Lösen und Löschen
/// geschehen stets atomisch mit ETags. Gutscheine werden über einen internen Anker in dieselbe Partition gepaart
/// (ADR 0005); der Anker ist keine Geldbuchung und bleibt hinter dieser Schnittstelle verborgen.
/// </summary>
public sealed class KassenVerknuepfungen(IAbrechnungStore store, IPersonenStore personenStore, ILogger<KassenVerknuepfungen> logger)
{
	public const string KonfliktMeldung = "Eine Buchung wurde zwischenzeitlich geändert oder bereits verknüpft. Bitte neu laden.";
	private const string ErstLoesen = "Bitte zuerst die Verknüpfung lösen. Beide Buchungen bleiben dabei erhalten.";
	private const string GegenbuchungBearbeiten = "Betrag und Person bitte über die verknüpfte Einnahme oder Ausgabe ändern.";
	private const string GutscheinSchreibschutz = "Gutscheindaten sind schreibgeschützt. Bitte die Barentnahme über den Gutschein zuordnen.";
	private const string GutscheinBleibt = "Der Gutschein bleibt erhalten. Bitte zuerst die Verknüpfung lösen, danach kann die Barentnahme gelöscht werden.";
	private const string Verknuepft = "Diese Buchung ist verknüpft. Bitte beide Buchungen gemeinsam löschen oder zuerst die Verknüpfung lösen.";

	public static string? KassenArt(string art) => art switch
	{
		AbrechnungValidierung.ArtAusgabe => AbrechnungValidierung.ArtBareinlage,
		AbrechnungValidierung.ArtEinnahme => AbrechnungValidierung.ArtBarentnahme,
		_ => null,
	};

	private const char SammelTrenner = ';';
	// Eine Table-Transaktion fasst höchstens 100 Vorgänge, einer davon ist die Kassenbewegung.
	private const int HoechstensVerknuepft = 99;

	private static string GutscheinId(string nummer) => $"g:{nummer}";

	/// <summary>Zerlegt <c>GegenbuchungId</c>: Eine Kassenbewegung mit Sammelverknüpfung trägt mehrere Ids.</summary>
	internal static string[] GegenIds(string? gegenbuchungId) =>
		gegenbuchungId?.Split(SammelTrenner, StringSplitOptions.RemoveEmptyEntries) ?? [];

	/// <summary>Die Namen der Kassen-Personen in fester Reihenfolge; leer, solange sie nicht eingerichtet sind.</summary>
	public Task<IReadOnlyList<string>> PersonenAsync(CancellationToken cancellationToken) => personenStore.GetNamenAsync(cancellationToken);

	/// <summary>Legt eine Buchung an, optional gemeinsam mit einer neuen oder vorhandenen Kassenbewegung.</summary>
	public async Task<VerknuepfungsErgebnis> AnlegenAsync(BuchungsCommand buchung, CancellationToken cancellationToken)
	{
		var personen = await PersonenAsync(cancellationToken).ConfigureAwait(false);
		var (entity, fehler) = AbrechnungValidierung.Erstelle(buchung, personen);
		if (entity is null) return VerknuepfungsErgebnis.Abgelehnt(fehler ?? "Ungültige Buchung.");
		return await SpeichernAsync(entity, null, buchung.KassenVerknuepfung, personen, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>Ändert eine Buchung; fehlendes <c>KassenVerknuepfung</c> erhält die Paarung, <c>Loesen</c> trennt sie.</summary>
	public async Task<VerknuepfungsErgebnis> AendernAsync(string id, BuchungsCommand buchung, CancellationToken cancellationToken)
	{
		var bestand = await store.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
		if (bestand is null) return VerknuepfungsErgebnis.NichtGefunden;
		if (bestand.GutscheinNummer is not null) return VerknuepfungsErgebnis.Abgelehnt(GutscheinSchreibschutz);

		var personen = await PersonenAsync(cancellationToken).ConfigureAwait(false);
		var (entity, fehler) = AbrechnungValidierung.Erstelle(buchung, personen);
		if (entity is null) return VerknuepfungsErgebnis.Abgelehnt(fehler ?? "Ungültige Buchung.");

		entity.PartitionKey = bestand.PartitionKey;
		entity.RowKey = bestand.RowKey;
		entity.Timestamp = bestand.Timestamp;
		entity.ETag = bestand.ETag;
		return await SpeichernAsync(entity, bestand, buchung.KassenVerknuepfung, personen, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>Löscht eine Buchung; ist sie verknüpft, nur gemeinsam mit ihrer Gegenbuchung und nie einen Gutschein.</summary>
	public async Task<VerknuepfungsErgebnis> LoeschenAsync(string id, bool mitGegenbuchung, CancellationToken cancellationToken)
	{
		try
		{
			var entity = await store.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
			if (entity is null) return VerknuepfungsErgebnis.NichtGefunden;
			if (entity.GutscheinNummer is not null) return VerknuepfungsErgebnis.Abgelehnt(GutscheinBleibt);
			List<AbrechnungSchreibvorgang> vorgaenge = [new(entity, AbrechnungSchreibart.Loeschen)];
			if (entity.GegenbuchungId is { } gegenId)
			{
				if (!mitGegenbuchung) return VerknuepfungsErgebnis.Abgelehnt(Verknuepft);
				if (GegenIds(gegenId).Length > 1) return VerknuepfungsErgebnis.Abgelehnt(BuchungsRegeln.Meldung("sammelLoesen"));
				var partner = await store.GetByIdAsync(gegenId, cancellationToken).ConfigureAwait(false);
				if (partner is null || !GegenIds(partner.GegenbuchungId).Contains(entity.RowKey)) return VerknuepfungsErgebnis.Konflikt;
				if (GegenIds(partner.GegenbuchungId).Length > 1) return VerknuepfungsErgebnis.Abgelehnt(BuchungsRegeln.Meldung("sammelLoesen"));
				if (partner.GutscheinNummer is not null) return VerknuepfungsErgebnis.Abgelehnt(GutscheinBleibt);
				vorgaenge.Add(new(partner, AbrechnungSchreibart.Loeschen));
			}
			await store.SchreibeGemeinsamAsync(vorgaenge, cancellationToken).ConfigureAwait(false);
			return VerknuepfungsErgebnis.Geloescht;
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 409 or 412)
		{
			logger.LogWarning("Abrechnungsbuchung mit RowKey {RowKey} wurde gleichzeitig verändert.", id);
			return VerknuepfungsErgebnis.Konflikt;
		}
	}

	/// <summary>
	/// Setzt, welche Einnahmen (Barentnahme) oder Ausgaben (Bareinlage) zu einer Kassenbewegung gehören; eine leere
	/// Liste löst alle. Ihre Beträge ergeben zusammen genau den Betrag der Kassenbewegung.
	/// </summary>
	public async Task<VerknuepfungsErgebnis> SammelZuordnenAsync(string kassenId, IReadOnlyList<string> buchungIds, CancellationToken cancellationToken)
	{
		try
		{
			var kasse = await store.GetByIdAsync(kassenId, cancellationToken).ConfigureAwait(false);
			if (kasse is null) return VerknuepfungsErgebnis.NichtGefunden;
			if (kasse.Art is not (AbrechnungValidierung.ArtBareinlage or AbrechnungValidierung.ArtBarentnahme))
				return VerknuepfungsErgebnis.Abgelehnt("Nur Bareinlagen und Barentnahmen können mehrere Buchungen zusammenfassen.");

			string[] neu = [.. buchungIds.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()).Distinct(StringComparer.Ordinal)];
			string[] alt = GegenIds(kasse.GegenbuchungId);
			if (neu.Union(alt).Count() > HoechstensVerknuepft)
				return VerknuepfungsErgebnis.Abgelehnt($"Höchstens {HoechstensVerknuepft} Buchungen lassen sich auf einmal verknüpfen.");

			var personen = await PersonenAsync(cancellationToken).ConfigureAwait(false);
			string? person = KassenPersonen.FuerBestand(personen, kasse.Art, kasse.Person);
			if (!KassenPersonen.IstGueltig(personen, person)) return VerknuepfungsErgebnis.Abgelehnt(KassenPersonen.AuswahlFehler);

			List<AbrechnungSchreibvorgang> vorgaenge = [new(kasse, AbrechnungSchreibart.Aendern)];
			double summe = 0;
			foreach (string id in neu)
			{
				var buchung = await store.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
				if (buchung is null || buchung.GutscheinNummer is not null) return VerknuepfungsErgebnis.Abgelehnt("Eine ausgewählte Buchung wurde nicht gefunden.");
				if (KassenArt(buchung.Art) != kasse.Art) return VerknuepfungsErgebnis.Abgelehnt("Die Kassenbewegung passt nicht zur Buchungsart.");
				if (buchung.GegenbuchungId is not null && buchung.GegenbuchungId != kasse.RowKey) return VerknuepfungsErgebnis.Konflikt;
				string? fehler = Pruefe(buchung, person, personen);
				if (fehler is not null) return VerknuepfungsErgebnis.Abgelehnt(fehler);
				summe += buchung.Betrag;
				buchung.GegenbuchungId = kasse.RowKey;
				buchung.PrivatPerson = person;
				vorgaenge.Add(new(buchung, AbrechnungSchreibart.Aendern));
			}
			if (neu.Length > 0 && Math.Round(summe, 2) != Math.Round(kasse.Betrag, 2))
				return VerknuepfungsErgebnis.Abgelehnt(BuchungsRegeln.Meldung("sammelSumme"));

			foreach (string id in alt.Except(neu))
			{
				var buchung = await store.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
				if (buchung is null || buchung.GegenbuchungId != kasse.RowKey) return VerknuepfungsErgebnis.Konflikt;
				if (buchung.GutscheinNummer is not null) return VerknuepfungsErgebnis.Abgelehnt("Bitte zuerst die Gutschein-Verknüpfung lösen.");
				buchung.GegenbuchungId = null;
				buchung.PrivatPerson = null;
				vorgaenge.Add(new(buchung, AbrechnungSchreibart.Aendern));
			}

			kasse.Person = person;
			kasse.GegenbuchungId = neu.Length == 0 ? null : string.Join(SammelTrenner, neu);
			await store.SchreibeGemeinsamAsync(vorgaenge, cancellationToken).ConfigureAwait(false);
			return VerknuepfungsErgebnis.Gespeichert(kasse);
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 409 or 412)
		{
			return VerknuepfungsErgebnis.Konflikt;
		}
	}

	/// <summary>Ordnet einem Gutschein eine Barentnahme zu, ändert die Zuordnung oder löst sie. Entity der Antwort trägt Gegenbuchung und Person.</summary>
	public async Task<VerknuepfungsErgebnis> GutscheinZuordnenAsync(GutscheinEntity gutschein,
		KassenVerknuepfungCommand wunsch, CancellationToken cancellationToken)
	{
		string id = GutscheinId(gutschein.Gutscheinnummer);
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
		if (bestand is null && wunsch.Loesen) return VerknuepfungsErgebnis.Gespeichert(anker);
		var personen = await PersonenAsync(cancellationToken).ConfigureAwait(false);
		return await SpeichernAsync(anker, bestand, wunsch, personen, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>Alle Geldbuchungen (ohne Anker) und die Gutschein-Zuordnungen für die gemeinsame Leseprojektion.</summary>
	public async Task<Kassenbestand> LeseAsync(CancellationToken cancellationToken)
	{
		var alle = await store.GetAllAsync(cancellationToken).ConfigureAwait(false);
		var personen = await PersonenAsync(cancellationToken).ConfigureAwait(false);
		var gutscheine = alle.Where(buchung => buchung.GutscheinNummer is not null)
			.ToDictionary(buchung => buchung.GutscheinNummer!, buchung => new GutscheinVerbindung(buchung.GegenbuchungId, buchung.PrivatPerson), StringComparer.Ordinal);
		return new Kassenbestand([.. alle.Where(buchung => buchung.GutscheinNummer is null)], gutscheine, personen);
	}

	private async Task<VerknuepfungsErgebnis> SpeichernAsync(AbrechnungEntity entity, AbrechnungEntity? bestand,
		KassenVerknuepfungCommand? wunsch, IReadOnlyList<string> personen, CancellationToken cancellationToken)
	{
		try
		{
			var plan = await PlaneAsync(entity, bestand, wunsch, personen, cancellationToken).ConfigureAwait(false);
			if (plan.Ablehnung is not null) return plan.Ablehnung;
			if (plan.Partner is null)
			{
				if (bestand is null) await store.AddAsync(entity, cancellationToken).ConfigureAwait(false);
				else await store.UpdateAsync(entity, cancellationToken).ConfigureAwait(false);
			}
			else
			{
				await store.SchreibeGemeinsamAsync([
					new(entity, bestand is null ? AbrechnungSchreibart.Anlegen : AbrechnungSchreibart.Aendern),
					new(plan.Partner, plan.PartnerNeu ? AbrechnungSchreibart.Anlegen : AbrechnungSchreibart.Aendern),
					.. (plan.Weitere ?? []).Select(weitere => new AbrechnungSchreibvorgang(weitere, AbrechnungSchreibart.Aendern)),
				], cancellationToken).ConfigureAwait(false);
			}
			return VerknuepfungsErgebnis.Gespeichert(entity);
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 409 or 412)
		{
			return VerknuepfungsErgebnis.Konflikt;
		}
	}

	private sealed record Plan(AbrechnungEntity? Partner = null, bool PartnerNeu = false, VerknuepfungsErgebnis? Ablehnung = null,
		IReadOnlyList<AbrechnungEntity>? Weitere = null)
	{
		public static Plan Ab(string meldung) => new(Ablehnung: VerknuepfungsErgebnis.Abgelehnt(meldung));
	}

	private Task<Plan> PlaneAsync(AbrechnungEntity entity, AbrechnungEntity? bestand, KassenVerknuepfungCommand? wunsch, IReadOnlyList<string> personen, CancellationToken ct)
	{
		if (bestand?.GegenbuchungId is { } gegenId) return PlaneBestehendeAsync(entity, bestand, gegenId, wunsch, personen, ct);
		if (wunsch is not null && !wunsch.Loesen) return PlaneNeueAsync(entity, wunsch, personen, ct);
		return Task.FromResult(new Plan());
	}

	private async Task<Plan> PlaneBestehendeAsync(AbrechnungEntity entity, AbrechnungEntity bestand, string gegenId,
		KassenVerknuepfungCommand? wunsch, IReadOnlyList<string> personen, CancellationToken ct)
	{
		if (GegenIds(gegenId).Length > 1) return await PlaneSammelKasseAsync(entity, bestand, wunsch, personen, ct).ConfigureAwait(false);
		var partner = await store.GetByIdAsync(gegenId, ct).ConfigureAwait(false);
		if (partner is null || !GegenIds(partner.GegenbuchungId).Contains(bestand.RowKey)) return new Plan(Ablehnung: VerknuepfungsErgebnis.Konflikt);
		partner = partner.Kopie();
		if (GegenIds(partner.GegenbuchungId).Length > 1) return await PlaneSammelMitgliedAsync(entity, bestand, partner, wunsch, ct).ConfigureAwait(false);
		if (wunsch?.Loesen == true)
		{
			partner.GegenbuchungId = null;
			partner.PrivatPerson = null;
			return new Plan(partner);
		}
		if (wunsch?.BuchungId is { Length: > 0 } id && id != partner.RowKey) return Plan.Ab(ErstLoesen);
		entity.GegenbuchungId = partner.RowKey;
		if (KassenArt(bestand.Art) is null)
		{
			// Die Kassenbewegung darf weiter eigene Notiz, Bezeichnung und Datum haben.
			bool betragOderPersonGeaendert = wunsch is not null || entity.Art != bestand.Art
				|| entity.Betrag != partner.Betrag || entity.Person != partner.PrivatPerson;
			return betragOderPersonGeaendert ? Plan.Ab(GegenbuchungBearbeiten) : new Plan(partner);
		}
		if (KassenArt(entity.Art) != partner.Art) return Plan.Ab(ErstLoesen);
		string? person = wunsch?.Person?.Trim() ?? bestand.PrivatPerson;
		string? fehler = Pruefe(entity, person, personen);
		if (fehler is not null) return Plan.Ab(fehler);
		entity.PrivatPerson = person;
		partner.Person = person;
		partner.Betrag = entity.Betrag;
		partner.Einzelpreis = entity.Betrag;
		return new Plan(partner);
	}

	/// <summary>Änderung an der Kassenbewegung einer Sammelverknüpfung: nur Lösen oder Angaben ohne Einfluss auf Betrag und Person.</summary>
	private async Task<Plan> PlaneSammelKasseAsync(AbrechnungEntity entity, AbrechnungEntity bestand,
		KassenVerknuepfungCommand? wunsch, IReadOnlyList<string> personen, CancellationToken ct)
	{
		if (wunsch?.Loesen == true)
		{
			var mitglieder = await LoeseAsync(GegenIds(bestand.GegenbuchungId), bestand.RowKey, ct).ConfigureAwait(false);
			return mitglieder is null ? new Plan(Ablehnung: VerknuepfungsErgebnis.Konflikt)
				: new Plan(mitglieder[0], Weitere: [.. mitglieder.Skip(1)]);
		}
		if (wunsch is not null || entity.Art != bestand.Art || entity.Betrag != bestand.Betrag
			|| entity.Person != KassenPersonen.FuerBestand(personen, bestand.Art, bestand.Person))
			return Plan.Ab(BuchungsRegeln.Meldung("sammelLoesen"));
		entity.GegenbuchungId = bestand.GegenbuchungId;
		return new Plan();
	}

	/// <summary>Änderung an einer Einnahme/Ausgabe einer Sammelverknüpfung; Lösen trennt die ganze Gruppe, damit die Summe stimmt.</summary>
	private async Task<Plan> PlaneSammelMitgliedAsync(AbrechnungEntity entity, AbrechnungEntity bestand, AbrechnungEntity kasse,
		KassenVerknuepfungCommand? wunsch, CancellationToken ct)
	{
		if (wunsch?.Loesen == true)
		{
			var andere = await LoeseAsync(GegenIds(kasse.GegenbuchungId).Where(id => id != bestand.RowKey), kasse.RowKey, ct).ConfigureAwait(false);
			if (andere is null) return new Plan(Ablehnung: VerknuepfungsErgebnis.Konflikt);
			kasse.GegenbuchungId = null;
			return new Plan(kasse, Weitere: andere);
		}
		bool anderePerson = wunsch?.Person is { } person && person.Trim() != bestand.PrivatPerson;
		bool andereKasse = wunsch?.BuchungId is { Length: > 0 } id && id != kasse.RowKey;
		if (anderePerson || andereKasse || entity.Art != bestand.Art || entity.Betrag != bestand.Betrag || !entity.Bezahlt)
			return Plan.Ab(BuchungsRegeln.Meldung("sammelLoesen"));
		entity.GegenbuchungId = kasse.RowKey;
		entity.PrivatPerson = bestand.PrivatPerson;
		return new Plan();
	}

	/// <summary>Die verknüpften Buchungen ohne ihre Verknüpfung; null, wenn eine inzwischen nicht mehr passt.</summary>
	private async Task<List<AbrechnungEntity>?> LoeseAsync(IEnumerable<string> ids, string kassenId, CancellationToken ct)
	{
		List<AbrechnungEntity> geloest = [];
		foreach (string id in ids)
		{
			var buchung = await store.GetByIdAsync(id, ct).ConfigureAwait(false);
			if (buchung is null || buchung.GegenbuchungId != kassenId) return null;
			buchung.GegenbuchungId = null;
			buchung.PrivatPerson = null;
			geloest.Add(buchung);
		}
		return geloest;
	}

	private async Task<Plan> PlaneNeueAsync(AbrechnungEntity entity, KassenVerknuepfungCommand wunsch, IReadOnlyList<string> personen, CancellationToken ct)
	{
		string? person = wunsch.Person?.Trim();
		string? fehler = Pruefe(entity, person, personen);
		if (fehler is not null) return Plan.Ab(fehler);
		string kassenArt = KassenArt(entity.Art)!;
		AbrechnungEntity partner;
		bool neu = false;
		if (!string.IsNullOrWhiteSpace(wunsch.BuchungId))
		{
			var vorhanden = await store.GetByIdAsync(wunsch.BuchungId.Trim(), ct).ConfigureAwait(false);
			if (vorhanden is null) return Plan.Ab("Die ausgewählte Kassenbewegung wurde nicht gefunden.");
			if (vorhanden.RowKey == entity.RowKey || vorhanden.Art != kassenArt)
				return Plan.Ab("Die Kassenbewegung passt nicht zur Buchungsart.");
			if (vorhanden.GegenbuchungId is not null) return new Plan(Ablehnung: VerknuepfungsErgebnis.Konflikt);
			if (vorhanden.Betrag != entity.Betrag) return Plan.Ab("Die verknüpften Buchungen müssen denselben Betrag haben.");
			if (KassenPersonen.FuerBestand(personen, vorhanden.Art, vorhanden.Person) != person)
				return Plan.Ab("Die ausgewählte Kassenbewegung gehört einer anderen Person.");
			partner = vorhanden.Kopie();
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
			neu = true;
		}
		entity.GegenbuchungId = partner.RowKey;
		entity.PrivatPerson = person;
		partner.GegenbuchungId = entity.RowKey;
		return new Plan(partner, neu);
	}

	private static string? Pruefe(AbrechnungEntity entity, string? person, IReadOnlyList<string> personen)
	{
		if (KassenArt(entity.Art) is null) return "Nur Einnahmen und Ausgaben können eine Kassenbewegung zuordnen.";
		if (!KassenPersonen.IstGueltig(personen, person)) return KassenPersonen.AuswahlFehler;
		if (!entity.Bezahlt) return BuchungsRegeln.Meldung("verknuepfungOffeneEinnahme");
		if (!double.IsFinite(entity.Betrag) || entity.Betrag <= 0) return BuchungsRegeln.Meldung("verknuepfungBetrag");
		return null;
	}
}
