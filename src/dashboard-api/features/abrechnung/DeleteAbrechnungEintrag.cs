using System.Net;
using Azure;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Abrechnung;

public sealed class DeleteAbrechnungEintrag
{
	private readonly Handler _handler;
	private readonly ILogger<DeleteAbrechnungEintrag> _logger;

	public DeleteAbrechnungEintrag(Handler handler, ILogger<DeleteAbrechnungEintrag> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("delete-abrechnung-eintrag")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "delete", Route = "abrechnung/{id}")] HttpRequestData req,
		string id)
	{
		bool deleted = await _handler.HandleAsync(new Command(id), req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (!deleted)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.NotFound, "Not Found", $"Buchung mit id '{id}' wurde nicht gefunden.").ConfigureAwait(false);
		}

		return req.CreateResponse(HttpStatusCode.NoContent);
	}

	public sealed record Command(string Id);

	public sealed class Handler(IAbrechnungStore store, ILogger<Handler> logger)
	{
		private readonly IAbrechnungStore _store = store;
		private readonly ILogger<Handler> _logger = logger;

		public async Task<bool> HandleAsync(Command command, CancellationToken cancellationToken)
		{
			try
			{
				await _store.DeleteAsync(command.Id, cancellationToken).ConfigureAwait(false);
				return true;
			}
			catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
			{
				_logger.LogWarning("Abrechnungsbuchung mit RowKey {RowKey} nicht gefunden.", command.Id);
				return false;
			}
		}
	}
}
