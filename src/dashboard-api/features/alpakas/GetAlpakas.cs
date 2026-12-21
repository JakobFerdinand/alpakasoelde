using System.Net;
using dashboard_api.shared.entities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Alpakas;

public sealed class GetAlpakas
{
	private readonly Handler _handler;
	private readonly ILogger<GetAlpakas> _logger;

	public GetAlpakas(Handler handler, ILogger<GetAlpakas> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("get-alpakas")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "alpakas")] HttpRequestData req)
	{
		IReadOnlyList<AlpakaListItem> alpakas = await _handler.HandleAsync(new Query(), req.FunctionContext.CancellationToken);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(alpakas).ConfigureAwait(false);
		return response;
	}

	public sealed record Query;

	public sealed record AlpakaListItem(string Id, string Name, string Geburtsdatum, string? ImageUrl);

	public sealed class Handler(IAlpakaStore store)
	{
		private readonly IAlpakaStore _store = store;

		public async Task<IReadOnlyList<AlpakaListItem>> HandleAsync(Query query, CancellationToken cancellationToken)
		{
			IReadOnlyList<AlpakaEntity> entities = await _store.GetAllAsync(cancellationToken).ConfigureAwait(false);
			return entities
				.Select(a => new AlpakaListItem(
					a.RowKey,
					a.Name,
					a.Geburtsdatum,
					_store.SignedImageUrl(a.ImageUrl)))
				.ToList();
		}
	}
}
