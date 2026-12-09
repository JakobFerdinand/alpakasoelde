using System.Globalization;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Produkte;

/// <summary>Die eine Projektion aller Produkte, die HTTP-Handler und Dashboard teilen.</summary>
public sealed record ProduktResult(string Id, string Name, double Preis, string? SortimentAus);

public static class ProduktProjektion
{
	internal static ProduktResult VonProdukt(ProduktEntity entity) => new(
		entity.RowKey,
		entity.Name,
		entity.Preis,
		entity.SortimentAus is null
			? null
			: entity.SortimentAus.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
}
