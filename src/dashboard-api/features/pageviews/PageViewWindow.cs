namespace DashboardApi.Features.PageViews;

/// <summary>
/// The requested span of page views: the last <paramref name="Days"/> days, or
/// from <paramref name="Start"/> up to <paramref name="End"/> (exclusive) for a
/// custom date range. Days are UTC days, like the series periods.
/// </summary>
public sealed record PageViewWindow(int Days, DateTimeOffset? Start = null, DateTimeOffset? End = null)
{
	public const int TableLookbackDays = 180;
	private const int DefaultDays = 28;

	/// <summary>
	/// The one parse of the window parameters: every malformed input silently
	/// falls back and the lookback is capped at <see cref="TableLookbackDays"/>.
	/// </summary>
	public static PageViewWindow Parse(string? daysParam, string? fromParam, string? toParam)
	{
		int days = DefaultDays;
		if (int.TryParse(daysParam, out int requestedDays) && requestedDays > 0)
		{
			days = Math.Min(requestedDays, TableLookbackDays);
		}

		DateTimeOffset? start = null;
		DateTimeOffset? end = null;
		if (DateOnly.TryParse(fromParam, out DateOnly from) && DateOnly.TryParse(toParam, out DateOnly to) && to >= from)
		{
			days = Math.Min(to.DayNumber - from.DayNumber + 1, TableLookbackDays);
			start = StartOfDay(from);
			// "to" counts as a whole day; there are no views after today.
			DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
			end = StartOfDay(to < today ? to : today).AddDays(1);
		}

		return new PageViewWindow(days, start, end);
	}

	/// <summary>At most <paramref name="maxDays"/> days, keeping the latest ones.</summary>
	public PageViewWindow CappedAt(int maxDays) => this with
	{
		Days = Math.Min(Days, maxDays),
		Start = End - Start > TimeSpan.FromDays(maxDays) ? End?.AddDays(-maxDays) : Start,
	};

	private static DateTimeOffset StartOfDay(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}
