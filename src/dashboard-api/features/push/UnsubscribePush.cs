using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Push;

public sealed class UnsubscribePush(UnsubscribePush.Handler handler, ILogger<UnsubscribePush> logger)
{
	[Function("unsubscribe-push")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = "push/unsubscribe")] HttpRequestData req)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<EndpointRequest>(req, "unsubscribe-push", logger, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		if (string.IsNullOrWhiteSpace(payload?.Endpoint))
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Ein Endpoint muss angegeben werden.").ConfigureAwait(false);
		}

		await handler.HandleAsync(payload.Endpoint, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		return req.CreateResponse(HttpStatusCode.NoContent);
	}

	public sealed record EndpointRequest(string? Endpoint);

	public sealed class Handler(IPushAboStore store)
	{
		public Task HandleAsync(string endpoint, CancellationToken cancellationToken) => store.DeleteAsync(endpoint, cancellationToken);
	}
}
