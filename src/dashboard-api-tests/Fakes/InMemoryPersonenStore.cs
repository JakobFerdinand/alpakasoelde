using DashboardApi.Features.Personen;

namespace DashboardApi.Tests.Fakes;

/// <summary>Die Namen der Test-Personen; im Code stehen nur diese erfundenen Namen.</summary>
internal static class TestPersonen
{
	public const string Eins = "Person Eins";
	public const string Zwei = "Person Zwei";
}

internal sealed class InMemoryPersonenStore(params string[] namen) : IPersonenStore
{
	public List<string> Namen { get; } = [.. namen];

	public Task<IReadOnlyList<string>> GetNamenAsync(CancellationToken cancellationToken) =>
		Task.FromResult<IReadOnlyList<string>>([.. Namen]);

	public Task AddAsync(IReadOnlyList<string> namen, CancellationToken cancellationToken)
	{
		Namen.AddRange(namen);
		return Task.CompletedTask;
	}
}
