using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Abrechnung;

public sealed class AddAbrechnungEintrag
{
	private readonly Handler _handler;
	private readonly ILogger<AddAbrechnungEintrag> _logger;

	public AddAbrechnungEintrag(Handler handler, ILogger<AddAbrechnungEintrag> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("add-abrechnung-eintrag")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = "abrechnung")] HttpRequestData req)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<BuchungsRequest>(req, "add-abrechnung-eintrag", _logger).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		if (payload is null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Eine Buchung muss angegeben werden.").ConfigureAwait(false);
		}

		BuchungsCommand command = payload.ToCommand();

		var (result, error) = await _handler.HandleAsync(command, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", error).ConfigureAwait(false);
		}

		var created = req.CreateResponse(HttpStatusCode.Created);
		await created.WriteAsJsonAsync(result).ConfigureAwait(false);
		return created;
	}

	public sealed class Handler(KassenVerknuepfungen kasse, ILogger<Handler> logger)
	{
		public async Task<(EintragResult? Result, string? Error)> HandleAsync(BuchungsCommand command, CancellationToken cancellationToken)
		{
			var ergebnis = await kasse.AnlegenAsync(command, cancellationToken).ConfigureAwait(false);
			if (!ergebnis.Erfolg) return (null, ergebnis.Meldung);
			logger.LogInformation("Abrechnungsbuchung {Bezeichnung} gespeichert", ergebnis.Entity!.Bezeichnung);
			return (AbrechnungProjektion.VonBuchung(ergebnis.Entity, await kasse.PersonenAsync(cancellationToken).ConfigureAwait(false)), null);
		}
	}
}
