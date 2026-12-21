using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Abrechnung;

public sealed class UpdateAbrechnungEintrag
{
	private readonly Handler _handler;
	private readonly ILogger<UpdateAbrechnungEintrag> _logger;

	public UpdateAbrechnungEintrag(Handler handler, ILogger<UpdateAbrechnungEintrag> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("update-abrechnung-eintrag")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "abrechnung/{id}")] HttpRequestData req,
		string id)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<BuchungsRequest>(req, "update-abrechnung-eintrag", _logger).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		if (payload is null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Eine Buchung muss angegeben werden.").ConfigureAwait(false);
		}

		BuchungsCommand command = payload.ToCommand();

		var (result, error) = await _handler.HandleAsync(new Command(id), command, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
		{
			bool notFound = string.Equals(error, Handler.NichtGefunden, StringComparison.Ordinal);
			return await ProblemDetailsResponses.CreateAsync(req, notFound ? HttpStatusCode.NotFound : HttpStatusCode.BadRequest, notFound ? "Not Found" : "Bad Request", error).ConfigureAwait(false);
		}

		var ok = req.CreateResponse(HttpStatusCode.OK);
		await ok.WriteAsJsonAsync(result).ConfigureAwait(false);
		return ok;
	}

	public sealed record Command(string Id);
	public sealed class Handler(KassenVerknuepfungen kasse, ILogger<Handler> logger)
	{
		internal const string NichtGefunden = "Die Buchung wurde nicht gefunden.";

		public async Task<(EintragResult? Result, string? Error)> HandleAsync(Command command, BuchungsCommand buchung, CancellationToken cancellationToken)
		{
			var ergebnis = await kasse.AendernAsync(command.Id, buchung, cancellationToken).ConfigureAwait(false);
			if (ergebnis.Status == VerknuepfungsStatus.NichtGefunden) return (null, NichtGefunden);
			if (!ergebnis.Erfolg) return (null, ergebnis.Meldung);
			logger.LogInformation("Abrechnungsbuchung {Id} aktualisiert", command.Id);
			return (AbrechnungProjektion.VonBuchung(ergebnis.Entity!, await kasse.PersonenAsync(cancellationToken).ConfigureAwait(false)), null);
		}
	}
}
