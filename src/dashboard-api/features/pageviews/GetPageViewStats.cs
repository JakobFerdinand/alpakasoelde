using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.PageViews;

public sealed class GetPageViewStats
{
	private const int HourGranularityMaxDays = 28;

	private readonly Handler _handler;
	private readonly ILogger<GetPageViewStats> _logger;

	public GetPageViewStats(Handler handler, ILogger<GetPageViewStats> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("get-pageview-stats")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "pageviews/stats")] HttpRequestData req)
	{
		Query query = Parse(
			req.Query["days"],
			req.Query["from"],
			req.Query["to"],
			req.Query["granularity"],
			req.Query["groupBy"]);

		Result result = await _handler.HandleAsync(query, req.FunctionContext.CancellationToken);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	/// <summary>
	/// The one parse of the stats query string: every malformed input silently
	/// falls back (exactly as the endpoint always behaved) and hour granularity
	/// never reaches beyond <see cref="HourGranularityMaxDays"/>.
	/// </summary>
	internal static Query Parse(string? daysParam, string? fromParam, string? toParam, string? granularityParam, string? groupByParam)
	{
		PageViewWindow window = PageViewWindow.Parse(daysParam, fromParam, toParam);

		string granularity = granularityParam is "week" or "day" or "hour" ? granularityParam : "week";

		string groupBy = groupByParam is "total" or "path" or "device" or "origin" ? groupByParam : "path";

		if (granularity == "hour")
		{
			window = window.CappedAt(HourGranularityMaxDays);
		}

		return new Query(window, granularity, groupBy);
	}

	public sealed record Query(PageViewWindow Window, string Granularity, string GroupBy);

	public sealed record Result(int Total, int UniquePaths, IReadOnlyList<PathCount> TopPaths, IReadOnlyList<DeviceCount> Devices, IReadOnlyList<OriginCount> Origins, IReadOnlyList<Bucket> Series, int Sessions, int Visitors, IReadOnlyList<NavigationCount> Navigations, IReadOnlyList<AudienceBucket> AudienceSeries, string Granularity, string GroupBy);

	public sealed record PathCount(string Path, int Count);

	public sealed record DeviceCount(string Category, int Count);

	public sealed record OriginCount(string Domain, int Count);

	public sealed record NavigationCount(string Type, int Count);

	public sealed record Bucket(string Period, string? Group, int Count);

	public sealed record AudienceBucket(string Period, int Visitors, int Sessions);

	public sealed class Handler(IPageViewReadStore store)
	{
		private const int ChartPathsLimit = 6;
		private const int ChartOriginsLimit = 6;
		private const string OtherBucketLabel = "Übrige";

		private readonly IPageViewReadStore _store = store;

		public async Task<Result> HandleAsync(Query query, CancellationToken cancellationToken)
		{
			(DateTimeOffset windowStart, DateTimeOffset lastInstant, IReadOnlyList<PageView> inWindow) =
				await PageViewLog.ReadAsync(_store, query.Window, cancellationToken).ConfigureAwait(false);

			int total = inWindow.Count;
			int uniquePaths = inWindow.Select(p => p.Path).Distinct(StringComparer.Ordinal).Count();

			List<PathCount> topPaths = inWindow
				.GroupBy(p => p.Path)
				.OrderByDescending(g => g.Count())
				.ThenBy(g => g.Key)
				.Take(10)
				.Select(g => new PathCount(g.Key, g.Count()))
				.ToList();

			List<DeviceCount> devices = inWindow
				.GroupBy(p => p.DeviceCategory)
				.OrderByDescending(g => g.Count())
				.ThenBy(g => PageViewLog.DeviceCategories.TakeWhile(c => c != g.Key).Count())
				.Select(g => new DeviceCount(g.Key, g.Count()))
				.ToList();

			var externalPageViews = inWindow
				.Where(p => p.ExternalOrigin != null)
				.ToList();

			List<OriginCount> origins = externalPageViews
				.GroupBy(p => p.ExternalOrigin!, StringComparer.Ordinal)
				.OrderByDescending(g => g.Count())
				.ThenBy(g => g.Key, StringComparer.Ordinal)
				.Take(10)
				.Select(g => new OriginCount(g.Key, g.Count()))
				.ToList();

			int sessions = inWindow
				.Where(p => p.SessionId != null)
				.Select(p => p.SessionId!)
				.Distinct(StringComparer.Ordinal)
				.Count();

			int visitors = inWindow
				.Where(p => p.VisitorId != null)
				.Select(p => p.VisitorId!)
				.Distinct(StringComparer.Ordinal)
				.Count();

			List<NavigationCount> navigations = inWindow
				.Where(p => !string.IsNullOrWhiteSpace(p.NavigationType))
				.GroupBy(p => p.NavigationType!.Trim(), StringComparer.Ordinal)
				.OrderByDescending(g => g.Count())
				.ThenBy(g => g.Key, StringComparer.Ordinal)
				.Select(g => new NavigationCount(g.Key, g.Count()))
				.ToList();

			List<string> chartPaths = topPaths.Take(ChartPathsLimit).Select(p => p.Path).ToList();
			int chartTopCount = inWindow.Count(p => chartPaths.Contains(p.Path));
			if (total - chartTopCount > 0)
			{
				chartPaths.Add(OtherBucketLabel);
			}

			HashSet<string> chartPathSet = [.. chartPaths];
			List<string> chartOrigins = origins.Take(ChartOriginsLimit).Select(o => o.Domain).ToList();
			if (externalPageViews.Count - origins.Take(ChartOriginsLimit).Sum(o => o.Count) > 0)
			{
				chartOrigins.Add(OtherBucketLabel);
			}
			HashSet<string> chartOriginSet = new(chartOrigins, StringComparer.Ordinal);

			var buckets = new Dictionary<(DateTime Period, string? Group), int>();
			foreach (PageView pageView in inWindow)
			{
				DateTime period = GetPeriodStart(pageView.TimestampUtc, query.Granularity);

				string? group;
				if (query.GroupBy == "total")
				{
					group = null;
				}
				else if (query.GroupBy == "path")
				{
					group = chartPathSet.Contains(pageView.Path) ? pageView.Path : OtherBucketLabel;
				}
				else if (query.GroupBy == "device")
				{
					group = pageView.DeviceCategory;
				}
				else
				{
					if (pageView.ExternalOrigin is null)
					{
						continue;
					}

					group = chartOriginSet.Contains(pageView.ExternalOrigin) ? pageView.ExternalOrigin : OtherBucketLabel;
				}

				var key = (period, group);
				buckets[key] = buckets.GetValueOrDefault(key) + 1;
			}

			List<Bucket> series = [];
			DateTime periodStart = GetPeriodStart(windowStart, query.Granularity);
			DateTime lastPeriodStart = GetPeriodStart(lastInstant, query.Granularity);
			TimeSpan step = query.Granularity switch
			{
				"hour" => TimeSpan.FromHours(1),
				"day" => TimeSpan.FromDays(1),
				_ => TimeSpan.FromDays(7),
			};

			IReadOnlyList<string> groups = query.GroupBy switch
			{
				"device" => PageViewLog.DeviceCategories,
				"origin" => chartOrigins,
				_ => chartPaths,
			};

			for (DateTime period = periodStart; period <= lastPeriodStart; period += step)
			{
				string periodString = FormatPeriod(period, query.Granularity);

				if (query.GroupBy == "total")
				{
					series.Add(new Bucket(periodString, null, buckets.GetValueOrDefault((period, null))));
				}
				else
				{
					foreach (string group in groups)
					{
						series.Add(new Bucket(periodString, group, buckets.GetValueOrDefault((period, group))));
					}
				}
			}

			List<AudienceBucket> audienceSeries = BuildAudienceSeries(inWindow, windowStart, lastInstant, query.Granularity);

			return new Result(total, uniquePaths, topPaths, devices, origins, series, sessions, visitors, navigations, audienceSeries, query.Granularity, query.GroupBy);
		}

		private static DateTime GetWeekStart(DateTimeOffset value)
		{
			DateTime date = value.UtcDateTime.Date;
			int diff = ((int)date.DayOfWeek + 6) % 7;
			return date.AddDays(-diff);
		}

		private static DateTime GetPeriodStart(DateTimeOffset value, string granularity)
		{
			return granularity switch
			{
				"day" => value.UtcDateTime.Date,
				"hour" => value.UtcDateTime.Date.AddHours(value.UtcDateTime.Hour),
				_ => GetWeekStart(value),
			};
		}

		private static string FormatPeriod(DateTime period, string granularity)
		{
			return granularity == "hour" ? period.ToString("yyyy-MM-dd'T'HH:mm") : period.ToString("yyyy-MM-dd");
		}

		private static List<AudienceBucket> BuildAudienceSeries(
			IReadOnlyList<PageView> inWindow,
			DateTimeOffset windowStart,
			DateTimeOffset lastInstant,
			string granularity)
		{
			var byPeriod = new Dictionary<DateTime, (HashSet<string> Visitors, HashSet<string> Sessions)>();
			foreach (PageView pv in inWindow)
			{
				DateTime period = GetPeriodStart(pv.TimestampUtc, granularity);
				if (!byPeriod.TryGetValue(period, out var bucket))
				{
					bucket = (new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));
					byPeriod[period] = bucket;
				}
				if (pv.VisitorId != null)
				{
					bucket.Visitors.Add(pv.VisitorId);
				}
				if (pv.SessionId != null)
				{
					bucket.Sessions.Add(pv.SessionId);
				}
			}

			var result = new List<AudienceBucket>();
			DateTime periodStart = GetPeriodStart(windowStart, granularity);
			DateTime lastPeriodStart = GetPeriodStart(lastInstant, granularity);
			TimeSpan step = granularity switch
			{
				"hour" => TimeSpan.FromHours(1),
				"day" => TimeSpan.FromDays(1),
				_ => TimeSpan.FromDays(7),
			};

			for (DateTime period = periodStart; period <= lastPeriodStart; period += step)
			{
				string periodString = FormatPeriod(period, granularity);
				if (byPeriod.TryGetValue(period, out var counts))
				{
					result.Add(new AudienceBucket(periodString, counts.Visitors.Count, counts.Sessions.Count));
				}
				else
				{
					result.Add(new AudienceBucket(periodString, 0, 0));
				}
			}

			return result;
		}
	}
}
