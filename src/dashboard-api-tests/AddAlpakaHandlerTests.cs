using DashboardApi.Features.Alpakas;
using DashboardApi.Tests.Fakes;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

public sealed class AddAlpakaHandlerTests
{
	/// A stream that only claims to be large, so the size guard can be exercised
	/// without allocating 15MB.
	private sealed class OversizedStream(long length) : MemoryStream
	{
		public override long Length => length;
	}

	private const long MaxImageSizeBytes = 15 * 1024 * 1024;

	private static AlpakaImagePayload Image(string fileName = "richard.jpg", Stream? content = null)
		=> new(content ?? new MemoryStream([1, 2, 3]), fileName, "image/jpeg");

	private static (AddAlpaka.Handler Handler, InMemoryAlpakaStore Store) CreateHandler(string? storedImageUrl = "https://storage/alpakas/richard.jpg")
	{
		InMemoryAlpakaStore store = new() { StoredImageUrl = storedImageUrl };
		return (new AddAlpaka.Handler(store, NullLogger<AddAlpaka.Handler>.Instance), store);
	}

	[Fact]
	public async Task An_alpaka_without_an_image_is_stored_on_the_alpaka_partition()
	{
		var (handler, store) = CreateHandler();

		AddAlpaka.Response response = await handler.HandleAsync(
			new AddAlpaka.Command("  Richard  ", "  2019-04-01  ", null),
			TestContext.Current.CancellationToken);

		Assert.True(response.IsValid);
		AlpakaEntity stored = Assert.Single(store.Entities);
		Assert.Equal("AlpakaPartition", stored.PartitionKey);
		Assert.Equal("Richard", stored.Name);
		Assert.Equal("2019-04-01", stored.Geburtsdatum);
		Assert.Null(stored.ImageUrl);
		Assert.Empty(store.ReplacedUrls);
		Assert.Equal(new AddAlpaka.Result(stored.RowKey, "Richard", "2019-04-01", null), response.Result);
	}

	[Fact]
	public async Task An_uploaded_image_url_is_stored_on_the_alpaka()
	{
		var (handler, store) = CreateHandler();

		AddAlpaka.Response response = await handler.HandleAsync(
			new AddAlpaka.Command("Richard", "2019-04-01", Image()),
			TestContext.Current.CancellationToken);

		Assert.True(response.IsValid);
		Assert.Equal([null], store.ReplacedUrls);
		Assert.Equal("https://storage/alpakas/richard.jpg", Assert.Single(store.Entities).ImageUrl);
	}

	[Fact]
	public async Task An_unsupported_image_type_leaves_the_alpaka_without_a_picture()
	{
		// Anything that is not png/jpg/jpeg is never uploaded, and the
		// alpaka is still created rather than the whole request failing.
		var (handler, store) = CreateHandler();

		AddAlpaka.Response response = await handler.HandleAsync(
			new AddAlpaka.Command("Richard", "2019-04-01", Image("richard.gif")),
			TestContext.Current.CancellationToken);

		Assert.True(response.IsValid);
		Assert.Empty(store.ReplacedUrls);
		Assert.Null(Assert.Single(store.Entities).ImageUrl);
	}

	[Fact]
	public async Task An_oversized_image_is_rejected_before_anything_is_uploaded_or_stored()
	{
		var (handler, store) = CreateHandler();

		AddAlpaka.Response response = await handler.HandleAsync(
			new AddAlpaka.Command("Richard", "2019-04-01", Image(content: new OversizedStream(MaxImageSizeBytes + 1))),
			TestContext.Current.CancellationToken);

		Assert.False(response.IsValid);
		Assert.Equal(["Image file exceeds the maximum allowed size of 15MB."], response.ValidationErrors);
		Assert.Empty(store.ReplacedUrls);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task An_image_exactly_on_the_limit_is_accepted()
	{
		var (handler, store) = CreateHandler();

		AddAlpaka.Response response = await handler.HandleAsync(
			new AddAlpaka.Command("Richard", "2019-04-01", Image(content: new OversizedStream(MaxImageSizeBytes))),
			TestContext.Current.CancellationToken);

		Assert.True(response.IsValid);
		Assert.Single(store.Entities);
	}

	[Fact]
	public async Task Missing_fields_are_named_together_and_nothing_is_stored()
	{
		var (handler, store) = CreateHandler();

		AddAlpaka.Response response = await handler.HandleAsync(
			new AddAlpaka.Command("   ", "", null),
			TestContext.Current.CancellationToken);

		Assert.False(response.IsValid);
		Assert.Equal(["Name", "Geburtsdatum"], response.ValidationErrors);
		Assert.Empty(store.Entities);
	}

	[Fact]
	public async Task An_oversized_name_is_rejected()
	{
		var (handler, store) = CreateHandler();

		AddAlpaka.Response response = await handler.HandleAsync(
			new AddAlpaka.Command(new string('n', 101), "2019-04-01", null),
			TestContext.Current.CancellationToken);

		Assert.False(response.IsValid);
		Assert.Equal(["Name exceeds 100 characters."], response.ValidationErrors);
		Assert.Empty(store.Entities);
	}
}
