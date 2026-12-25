using System.Net;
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

	private static TableServiceClient Tables(HttpStatusCode status)
	{
		TableClientOptions options = new() { Transport = new HttpClientTransport(new StatusHandler(status)) };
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
	public async Task Setting_the_read_state_of_a_missing_message_reports_not_found()
	{
		TableMessageStore store = new(Tables(HttpStatusCode.NotFound));

		Assert.False(await store.SetReadAsync("weg", true, TestContext.Current.CancellationToken));
	}
}
