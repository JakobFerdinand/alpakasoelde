using DashboardApi.Features.Abrechnung;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests.Fakes;

internal static class Kasse
{
	public static KassenVerknuepfungen Fuer(IAbrechnungStore store) => new(store, new InMemoryPersonenStore(TestPersonen.Eins, TestPersonen.Zwei), NullLogger<KassenVerknuepfungen>.Instance);
}
