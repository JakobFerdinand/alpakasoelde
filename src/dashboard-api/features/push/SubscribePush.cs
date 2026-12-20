using System.Net;
using dashboard_api.shared.entities;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Push;

public sealed class SubscribePush(SubscribePush.Handler handler, ILogger<SubscribePush> logger)
{
	[Function("subscribe-push")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "push/subscription")] HttpRequestData req)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<PushAboRequest>(req, "subscribe-push", logger, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		string? error = await handler.HandleAsync(payload, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", error).ConfigureAwait(false);
		}

		return req.CreateResponse(HttpStatusCode.NoContent);
	}

	public sealed class Handler(IPushAboStore store)
	{
		/// <summary>Speichert das Abo (ein erneutes Anmelden desselben Geräts überschreibt es); liefert einen Fehlertext oder <c>null</c>.</summary>
		public async Task<string?> HandleAsync(PushAboRequest? request, CancellationToken cancellationToken)
		{
			string? error = PushAbos.Validate(request);
			if (error is not null) return error;

			await store.UpsertAsync(new PushAboEntity
			{
				PartitionKey = PushAbos.Partition,
				RowKey = PushAbos.RowKeyFor(request!.Endpoint!),
				Endpoint = request.Endpoint!,
				P256dh = request.P256dh!,
				Auth = request.Auth!,
			}, cancellationToken).ConfigureAwait(false);
			return null;
		}
	}
}
