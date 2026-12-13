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

	public sealed class Handler(IAbrechnungStore store, ILogger<Handler> logger)
	{
		private readonly IAbrechnungStore _store = store;
		private readonly ILogger<Handler> _logger = logger;

		public async Task<(bool Deleted, string? Error)> HandleAsync(Command command, CancellationToken cancellationToken)
		{
			try
			{
				var entity = await _store.GetByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
				if (entity is null) return (false, null);
				if (entity.GutscheinNummer is not null) return (false, GutscheinLoeschFehler);
				List<AbrechnungSchreibvorgang> vorgaenge = [new(entity, AbrechnungSchreibart.Loeschen)];
				if (entity.GegenbuchungId is { } gegenId)
				{
					if (!command.MitGegenbuchung)
						return (false, "Diese Buchung ist verknüpft. Bitte beide Buchungen gemeinsam löschen oder zuerst die Verknüpfung lösen.");
					var partner = await _store.GetByIdAsync(gegenId, cancellationToken).ConfigureAwait(false);
					if (partner is null || partner.GegenbuchungId != entity.RowKey) return (false, KassenVerknuepfungen.Konflikt);
					if (partner.GutscheinNummer is not null) return (false, GutscheinLoeschFehler);
					vorgaenge.Add(new(partner, AbrechnungSchreibart.Loeschen));
				}
				await _store.SchreibeGemeinsamAsync(vorgaenge, cancellationToken).ConfigureAwait(false);
				return (true, null);
			}
			catch (RequestFailedException ex) when (ex.Status is 404 or 409 or 412)
			{
				_logger.LogWarning("Abrechnungsbuchung mit RowKey {RowKey} wurde gleichzeitig verändert.", command.Id);
				return (false, KassenVerknuepfungen.Konflikt);
			}
		}
		internal const string GutscheinLoeschFehler = "Der Gutschein bleibt erhalten. Bitte zuerst die Verknüpfung lösen, danach kann die Barentnahme gelöscht werden.";
	}
}
