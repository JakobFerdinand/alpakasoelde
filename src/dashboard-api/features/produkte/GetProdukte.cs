using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace DashboardApi.Features.Produkte;

public sealed class GetProdukte
{
	private readonly Handler _handler;

	public GetProdukte(Handler handler)
	{
		_handler = handler;
	}

	[Function("get-produkte")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "produkte")] HttpRequestData req)
	{
		IReadOnlyList<ProduktResult> produkte = await _handler.HandleAsync(req.FunctionContext.CancellationToken).ConfigureAwait(false);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(produkte).ConfigureAwait(false);
		return response;
	}

	public sealed class Handler(IProduktStore store)
	{
		private readonly IProduktStore _store = store;

		/// <summary>Alle Produkte: die im Sortiment zuerst (alphabetisch), danach die aus dem Sortiment.</summary>
		public async Task<IReadOnlyList<ProduktResult>> HandleAsync(CancellationToken cancellationToken) =>
			[
				.. (await _store.GetAllAsync(cancellationToken).ConfigureAwait(false))
					.OrderBy(produkt => produkt.SortimentAus is not null)
					.ThenBy(produkt => produkt.Name, StringComparer.OrdinalIgnoreCase)
					.Select(ProduktProjektion.VonProdukt),
			];
	}
}
