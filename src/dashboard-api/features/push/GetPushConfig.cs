using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using DashboardApi.Shared;
using Microsoft.Extensions.Configuration;

namespace DashboardApi.Features.Push;

public sealed class GetPushConfig(GetPushConfig.Handler handler)
{
	[Function("get-push-config")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = "push/config")] HttpRequestData req)
	{
		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(handler.Handle()).ConfigureAwait(false);
		return response;
	}

	/// <summary>
	/// Ohne <c>PublicKey</c> ist Push nicht eingerichtet; die App zeigt dann „noch nicht eingerichtet“. Das Dashboard kennt nur den
	/// öffentlichen Schlüssel, gesendet wird vom <c>message-worker</c>.
	/// </summary>
	public sealed record Result(string? PublicKey);

	public sealed class Handler(IConfiguration configuration)
	{
		public Result Handle() => new(configuration[EnvironmentVariables.VapidPublicKey] is { Length: > 0 } key ? key : null);
	}
}
