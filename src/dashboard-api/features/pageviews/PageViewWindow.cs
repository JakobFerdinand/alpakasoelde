namespace DashboardApi.Features.PageViews;

/// <summary>
/// The requested span of page views: the last <paramref name="Days"/> days, or
/// from <paramref name="Start"/> on for a custom date range.
/// </summary>
public sealed record PageViewWindow(int Days, DateTimeOffset? Start = null)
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
		if (DateOnly.TryParse(fromParam, out DateOnly from) && DateOnly.TryParse(toParam, out DateOnly to) && to >= from)
		{
			days = Math.Min(to.DayNumber - from.DayNumber + 1, TableLookbackDays);
			start = StartOfDay(from);
		}

		return new PageViewWindow(days, start);
	}

	public PageViewWindow CappedAt(int maxDays) => this with { Days = Math.Min(Days, maxDays) };

	private static DateTimeOffset StartOfDay(DateOnly date) => new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}
