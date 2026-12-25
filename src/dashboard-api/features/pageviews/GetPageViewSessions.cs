using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.PageViews;

public sealed class GetPageViewSessions
{
	private const int MaxSessionIdLength = 64;

	private readonly Handler _handler;
	private readonly ILogger<GetPageViewSessions> _logger;

	public GetPageViewSessions(Handler handler, ILogger<GetPageViewSessions> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("get-pageview-sessions")]
	public async Task<HttpResponseData> RunSessions(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "pageviews/sessions")] HttpRequestData req)
	{
		PageViewWindow window = PageViewWindow.Parse(req.Query["days"], req.Query["from"], req.Query["to"]);

		int minPages = 1;
		if (int.TryParse(req.Query["minPages"], out int requestedMinPages) && requestedMinPages > 0)
		{
			minPages = Math.Min(requestedMinPages, 100);
		}

		int limit = 50;
		if (int.TryParse(req.Query["limit"], out int requestedLimit) && requestedLimit > 0)
		{
			limit = Math.Min(requestedLimit, 200);
		}

		string? visitor = req.Query["visitor"]?.Trim();
		if (string.IsNullOrEmpty(visitor) || visitor.Length > MaxSessionIdLength)
		{
			visitor = null;
		}

		string? path = req.Query["path"]?.Trim();
		if (string.IsNullOrEmpty(path))
		{
			path = null;
		}

		SessionListResult result = await _handler.HandleListAsync(new ListQuery(window, minPages, limit, visitor, path), req.FunctionContext.CancellationToken);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	[Function("get-pageview-session-by-id")]
	public async Task<HttpResponseData> RunSessionById(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "pageviews/sessions/{sessionId}")] HttpRequestData req,
		string sessionId)
	{
		string trimmedId = sessionId.Trim();
		if (trimmedId.Length == 0 || trimmedId.Length > MaxSessionIdLength)
		{
			var badRequest = req.CreateResponse(HttpStatusCode.BadRequest);
			await badRequest.WriteStringAsync("Ungültige Sitzungs-ID.").ConfigureAwait(false);
			return badRequest;
		}

		SessionDetailResult? result = await _handler.HandleDetailAsync(trimmedId, req.FunctionContext.CancellationToken);
		if (result is null)
		{
			var notFound = req.CreateResponse(HttpStatusCode.NotFound);
			await notFound.WriteStringAsync("Sitzung nicht gefunden.").ConfigureAwait(false);
			return notFound;
		}

		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(result).ConfigureAwait(false);
		return response;
	}

	public sealed record ListQuery(PageViewWindow Window, int MinPages, int Limit, string? Visitor, string? Path);

	public sealed record SessionSummary(string SessionId, string? VisitorId, DateTimeOffset StartedAt, DateTimeOffset LastSeenAt, int PageViews, int DurationSeconds, string EntryPath, string ExitPath, string? EntryReferrerHost, string DeviceCategory);

	public sealed record SessionEvent(DateTimeOffset TimestampUtc, string Path, string? ReferrerHost, string? NavigationType, string DeviceCategory, double? DwellSeconds);

	public sealed record SessionListResult(int WindowDays, IReadOnlyList<SessionSummary> Sessions, bool Truncated, int UngroupedPageViews);

	public sealed record SessionDetailResult(SessionSummary Summary, IReadOnlyList<SessionEvent> Events);

	public sealed class Handler(IPageViewReadStore store)
	{
		private readonly IPageViewReadStore _store = store;

		public async Task<SessionListResult> HandleListAsync(ListQuery query, CancellationToken cancellationToken)
		{
			IReadOnlyList<PageView> inWindow = (await PageViewLog.ReadAsync(_store, query.Window, cancellationToken).ConfigureAwait(false)).Views;

			int ungroupedPageViews = inWindow.Count(p => p.SessionId == null);

			IEnumerable<(SessionSummary Summary, List<PageView> Events)> sessions = inWindow
				.Where(p => p.SessionId != null)
				.GroupBy(p => p.SessionId!, StringComparer.Ordinal)
				.Select(g =>
				{
					List<PageView> events = OrderEvents(g);
					return (BuildSummary(events), events);
				});

			sessions = sessions.Where(s => s.Item1.PageViews >= query.MinPages);

			if (!string.IsNullOrWhiteSpace(query.Visitor))
			{
				sessions = sessions.Where(s => s.Item1.VisitorId != null && string.Equals(s.Item1.VisitorId, query.Visitor, StringComparison.Ordinal));
			}

			if (!string.IsNullOrWhiteSpace(query.Path))
			{
				sessions = sessions.Where(s => s.Events.Any(e => string.Equals(e.Path, query.Path, StringComparison.Ordinal)));
			}

			List<SessionSummary> matching = sessions.Select(s => s.Item1).ToList();

			bool truncated = matching.Count > query.Limit;

			List<SessionSummary> result = matching
				.OrderByDescending(s => s.LastSeenAt)
				.Take(query.Limit)
				.ToList();

			return new SessionListResult(query.Window.Days, result, truncated, ungroupedPageViews);
		}

		public async Task<SessionDetailResult?> HandleDetailAsync(string sessionId, CancellationToken cancellationToken)
		{
			IReadOnlyList<PageView> pageViews = await PageViewLog.ReadAllAsync(_store, cancellationToken).ConfigureAwait(false);

			List<PageView> matches = pageViews
				.Where(p => string.Equals(p.SessionId, sessionId, StringComparison.Ordinal))
				.ToList();

			if (matches.Count == 0)
			{
				return null;
			}

			List<PageView> events = OrderEvents(matches);

			var result = new List<SessionEvent>(events.Count);
			for (int i = 0; i < events.Count; i++)
			{
				PageView current = events[i];
				double? dwellSeconds = i < events.Count - 1
					? Math.Round((events[i + 1].TimestampUtc - current.TimestampUtc).TotalSeconds, 1)
					: null;
				result.Add(new SessionEvent(
					current.TimestampUtc,
					current.RawPath,
					current.ReferrerHost,
					current.NavigationType,
					current.DeviceCategory,
					dwellSeconds));
			}

			return new SessionDetailResult(BuildSummary(events), result);
		}

		private static List<PageView> OrderEvents(IEnumerable<PageView> events)
		{
			return events
				.OrderBy(e => e.TimestampUtc)
				.ThenBy(e => e.RowKey, StringComparer.Ordinal)
				.ToList();
		}

		private static SessionSummary BuildSummary(List<PageView> events)
		{
			PageView first = events[0];
			PageView last = events[^1];
			return new SessionSummary(
				first.SessionId!,
				first.VisitorId,
				first.TimestampUtc,
				last.TimestampUtc,
				events.Count,
				(int)(last.TimestampUtc - first.TimestampUtc).TotalSeconds,
				first.Path,
				last.Path,
				first.ReferrerHost,
				first.DeviceCategory);
		}
	}
}
