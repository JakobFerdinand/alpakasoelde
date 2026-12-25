using Azure.Data.Tables;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.PageViews;

/// <summary>
/// The one read side of the page views: which views are in a window, with
/// paths normalised and devices and referrers classified.
/// </summary>
public static class PageViewLog
{
	public static readonly IReadOnlyList<string> DeviceCategories = ["Mobil", "Tablet", "Laptop", "Breitbild"];

	public static async Task<WindowedPageViews> ReadAsync(IPageViewReadStore store, PageViewWindow window, CancellationToken cancellationToken)
	{
		IReadOnlyList<PageView> pageViews = await ReadAllAsync(store, cancellationToken).ConfigureAwait(false);

		DateTimeOffset now = DateTimeOffset.UtcNow;
		DateTimeOffset start = window.Start ?? now.AddDays(-window.Days);

		DateTimeOffset end = window.End ?? DateTimeOffset.MaxValue;
		DateTimeOffset lastInstant = window.End?.AddTicks(-1) is { } last && last < now ? last : now;

		return new WindowedPageViews(start, lastInstant, pageViews.Where(p => p.TimestampUtc >= start && p.TimestampUtc < end).ToList());
	}

	public static async Task<IReadOnlyList<PageView>> ReadAllAsync(IPageViewReadStore store, CancellationToken cancellationToken)
	{
		IReadOnlyList<PageViewEntity> entities = await store.GetAllAsync(cancellationToken).ConfigureAwait(false);

		return entities
			.Where(e => e.Timestamp.HasValue)
			.Select(Classify)
			.ToList();
	}

	private static PageView Classify(PageViewEntity entity) => new(
		entity.Timestamp!.Value,
		entity.RowKey,
		NormalizePath(entity.Path),
		entity.Path,
		GetDeviceCategory(entity.ViewportWidth),
		entity.ReferrerHost,
		GetExternalOrigin(entity.ReferrerHost),
		string.IsNullOrWhiteSpace(entity.SessionId) ? null : entity.SessionId.Trim(),
		string.IsNullOrWhiteSpace(entity.VisitorId) ? null : entity.VisitorId.Trim(),
		entity.NavigationType);

	private static string NormalizePath(string path)
	{
		string trimmed = path.Trim().TrimEnd('/');
		return trimmed.Length == 0 ? "/" : trimmed;
	}

	private static string GetDeviceCategory(int viewportWidth)
	{
		return viewportWidth switch
		{
			< 600 => "Mobil",
			< 1024 => "Tablet",
			< 1920 => "Laptop",
			_ => "Breitbild",
		};
	}

	private static string? GetExternalOrigin(string? referrerHost)
	{
		if (string.IsNullOrWhiteSpace(referrerHost))
		{
			return null;
		}

		string host = referrerHost.Trim().ToLowerInvariant();
		bool isInternal = host == "alpakasoelde.at"
			|| (host.StartsWith("lemon-hill-0ebd24003-", StringComparison.Ordinal)
				&& host.EndsWith(".westeurope.6.azurestaticapps.net", StringComparison.Ordinal));

		return isInternal ? null : host;
	}
}

/// <param name="Path">The normalised path; <paramref name="RawPath"/> is what the beacon sent.</param>
/// <param name="ExternalOrigin">The lowercased referrer host, or null without one or for our own hosts.</param>
public sealed record PageView(
	DateTimeOffset TimestampUtc,
	string RowKey,
	string Path,
	string RawPath,
	string DeviceCategory,
	string? ReferrerHost,
	string? ExternalOrigin,
	string? SessionId,
	string? VisitorId,
	string? NavigationType);

/// <summary>The views of a window, with the instants it spans.</summary>
public sealed record WindowedPageViews(DateTimeOffset Start, DateTimeOffset LastInstant, IReadOnlyList<PageView> Views);

public interface IPageViewReadStore
{
	Task<IReadOnlyList<PageViewEntity>> GetAllAsync(CancellationToken cancellationToken);
}

public sealed class TablePageViewReadStore(TableServiceClient tableServiceClient) : IPageViewReadStore
{
	private readonly TableServiceClient _tableServiceClient = tableServiceClient;

	public async Task<IReadOnlyList<PageViewEntity>> GetAllAsync(CancellationToken cancellationToken)
	{
		TableClient tableClient = _tableServiceClient.GetTableClient("pageviews");

		string windowStartDate = DateTime.UtcNow.AddDays(-PageViewWindow.TableLookbackDays).ToString("yyyy-MM-dd");
		string todayDate = DateTime.UtcNow.ToString("yyyy-MM-dd");
		string filter = $"PartitionKey ge 'Pv|{windowStartDate}' and PartitionKey le 'Pv|{todayDate}'";

		var items = new List<PageViewEntity>();
		await foreach (PageViewEntity entity in tableClient.QueryAsync<PageViewEntity>(filter, cancellationToken: cancellationToken))
		{
			items.Add(entity);
		}

		return items;
	}
}
