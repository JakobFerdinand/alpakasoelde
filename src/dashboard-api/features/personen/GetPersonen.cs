using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace DashboardApi.Features.Personen;

public sealed class GetPersonen(GetPersonen.Handler handler)
{
	[Function("get-personen")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "personen")] HttpRequestData req)
	{
		IReadOnlyList<string> namen = await handler.HandleAsync(req.FunctionContext.CancellationToken).ConfigureAwait(false);
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(namen).ConfigureAwait(false);
		return response;
	}

	public sealed class Handler(IPersonenStore store)
	{
		/// <summary>Die Namen der beiden Personen; leer, bis sie eingerichtet sind.</summary>
		public Task<IReadOnlyList<string>> HandleAsync(CancellationToken cancellationToken) =>
			store.GetNamenAsync(cancellationToken);
	}
}
