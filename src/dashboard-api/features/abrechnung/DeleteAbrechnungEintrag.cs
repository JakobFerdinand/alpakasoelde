using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace DashboardApi.Features.Abrechnung;

public sealed class DeleteAbrechnungEintrag
{
	private readonly Handler _handler;

	public DeleteAbrechnungEintrag(Handler handler)
	{
		_handler = handler;
	}

	[Function("delete-abrechnung-eintrag")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "delete", Route = "abrechnung/{id}")] HttpRequestData req,
		string id)
	{
		bool mitGegenbuchung = string.Equals(req.Query["mitGegenbuchung"], "true", StringComparison.OrdinalIgnoreCase);
		var (deleted, error) = await _handler.HandleAsync(new Command(id, mitGegenbuchung), req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.Conflict, "Conflict", error).ConfigureAwait(false);
		}
		if (!deleted)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.NotFound, "Not Found", $"Buchung mit id '{id}' wurde nicht gefunden.").ConfigureAwait(false);
		}

		return req.CreateResponse(HttpStatusCode.NoContent);
	}

	public sealed record Command(string Id, bool MitGegenbuchung = false);

	public sealed class Handler(KassenVerknuepfungen kasse)
	{
		public async Task<(bool Deleted, string? Error)> HandleAsync(Command command, CancellationToken cancellationToken)
		{
			var ergebnis = await kasse.LoeschenAsync(command.Id, command.MitGegenbuchung, cancellationToken).ConfigureAwait(false);
			return ergebnis.Status switch
			{
				VerknuepfungsStatus.Geloescht => (true, null),
				VerknuepfungsStatus.NichtGefunden => (false, null),
				_ => (false, ergebnis.Meldung),
			};
		}
	}
}
