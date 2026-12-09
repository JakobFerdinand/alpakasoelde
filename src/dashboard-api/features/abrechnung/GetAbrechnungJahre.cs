using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace DashboardApi.Features.Abrechnung;

public sealed class GetAbrechnungJahre
{
	private readonly GetAbrechnung.Handler _handler;

	public GetAbrechnungJahre(GetAbrechnung.Handler handler)
	{
		_handler = handler;
	}

	[Function("get-abrechnung-jahre")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "abrechnung/jahre")] HttpRequestData req)
	{
		IReadOnlyList<int> jahre = await _handler.HandleJahreAsync(req.FunctionContext.CancellationToken).ConfigureAwait(false);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(jahre).ConfigureAwait(false);
		return response;
	}
}
