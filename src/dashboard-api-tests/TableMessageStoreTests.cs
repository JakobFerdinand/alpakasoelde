using System.Net;
using System.Text;
using System.Text.Json;
using Azure;
using Azure.Core.Pipeline;
using Azure.Data.Tables;
using DashboardApi.Features.Messages;
using Microsoft.Extensions.Logging.Abstractions;

namespace DashboardApi.Tests;

/// <summary>Der echte Tabellenadapter gegen ein gestelltes HTTP: was das SDK aus einem Statuscode macht.</summary>
public sealed class TableMessageStoreTests
{
	private sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
			=> Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request });
	}

	/// <summary>Liefert beim Lesen die angegebene Zeile, nimmt das Schreiben an und merkt sich, was geschrieben wurde.</summary>
	private sealed class RowHandler(string row, HttpStatusCode writeStatus = HttpStatusCode.NoContent) : HttpMessageHandler
	{
		public List<string> Writes { get; } = [];

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			if (request.Method == HttpMethod.Get)
			{
				return new HttpResponseMessage(HttpStatusCode.OK)
				{
					RequestMessage = request,
					Content = new StringContent(row, Encoding.UTF8, "application/json"),
				};
			}

			Writes.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
			return new HttpResponseMessage(writeStatus) { RequestMessage = request };
		}
	}

	private const string OldRow = """
		{"odata.etag":"W/\"datetime'2025-06-01T08%3A30%3A00Z'\"","PartitionKey":"ContactPartition","RowKey":"m-1","Timestamp":"2025-06-01T08:30:00Z"}
		""";

	private const string NewRow = """
		{"odata.etag":"W/\"datetime'2025-06-09T08%3A30%3A00Z'\"","PartitionKey":"ContactPartition","RowKey":"m-1","Timestamp":"2025-06-09T08:30:00Z","ReceivedAt@odata.type":"Edm.DateTime","ReceivedAt":"2025-06-01T08:30:00Z"}
		""";

	private static TableServiceClient Tables(HttpStatusCode status) => Tables(new StatusHandler(status));

	private static TableServiceClient Tables(HttpMessageHandler handler)
	{
		TableClientOptions options = new() { Transport = new HttpClientTransport(handler) };
		options.Retry.MaxRetries = 0;
		return new TableServiceClient("UseDevelopmentStorage=true", options);
	}

	[Fact]
	public async Task Deleting_a_missing_message_reports_not_found_although_the_sdk_does_not_throw()
	{
		DeleteMessage.Handler handler = new(new TableMessageStore(Tables(HttpStatusCode.NotFound)), NullLogger<DeleteMessage.Handler>.Instance);

		Assert.False(await handler.HandleAsync(new DeleteMessage.Command("weg"), TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task A_storage_failure_other_than_not_found_is_not_swallowed()
	{
		TableMessageStore store = new(Tables(HttpStatusCode.ServiceUnavailable));

		await Assert.ThrowsAsync<RequestFailedException>(() => store.DeleteAsync("m-1", TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task The_first_write_to_an_old_row_persists_its_timestamp_as_received_at_in_the_same_update()
	{
		RowHandler rows = new(OldRow);

		Assert.True(await new TableMessageStore(Tables(rows)).SetReadAsync("m-1", true, TestContext.Current.CancellationToken));

		using JsonDocument written = JsonDocument.Parse(Assert.Single(rows.Writes));
		Assert.True(written.RootElement.GetProperty("IsRead").GetBoolean());
		Assert.Equal("Edm.DateTime", written.RootElement.GetProperty("ReceivedAt@odata.type").GetString());
		Assert.Equal(new DateTimeOffset(2025, 6, 1, 8, 30, 0, TimeSpan.Zero), written.RootElement.GetProperty("ReceivedAt").GetDateTimeOffset());
	}

	[Fact]
	public async Task A_row_with_received_at_keeps_it()
	{
		RowHandler rows = new(NewRow);

		Assert.True(await new TableMessageStore(Tables(rows)).SetReadAsync("m-1", false, TestContext.Current.CancellationToken));

		using JsonDocument written = JsonDocument.Parse(Assert.Single(rows.Writes));
		Assert.False(written.RootElement.TryGetProperty("ReceivedAt", out _));
	}

	[Fact]
	public async Task A_message_deleted_between_reading_and_writing_reports_not_found()
	{
		TableMessageStore store = new(Tables(new RowHandler(OldRow, HttpStatusCode.NotFound)));

		Assert.False(await store.SetReadAsync("m-1", true, TestContext.Current.CancellationToken));
	}

	[Fact]
	public async Task Setting_the_read_state_of_a_missing_message_reports_not_found()
	{
		TableMessageStore store = new(Tables(HttpStatusCode.NotFound));

		Assert.False(await store.SetReadAsync("weg", true, TestContext.Current.CancellationToken));
	}
}
