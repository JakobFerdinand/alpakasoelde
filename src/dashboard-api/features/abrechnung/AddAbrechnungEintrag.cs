using System.Net;
using System.Text.Json;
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
		BuchungsRequest? payload;
		try
		{
			payload = await JsonSerializer.DeserializeAsync<BuchungsRequest>(req.Body, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}).ConfigureAwait(false);
		}
		catch (JsonException ex)
		{
			_logger.LogWarning(ex, "Invalid JSON payload for add-abrechnung-eintrag.");
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Ungültiger Anfrageinhalt.").ConfigureAwait(false);
		}

		if (payload is null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Eine Buchung muss angegeben werden.").ConfigureAwait(false);
		}

		BuchungsCommand command = new(
			payload.Art ?? string.Empty,
			payload.Datum ?? string.Empty,
			payload.Bezeichnung ?? string.Empty,
			payload.Kategorie,
			payload.Person,
			payload.Anzahl,
			payload.Einzelpreis,
			payload.Betrag,
			payload.Zahlart,
			payload.Bezahlt);

		var (result, error) = await _handler.HandleAsync(command, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", error).ConfigureAwait(false);
		}

		var created = req.CreateResponse(HttpStatusCode.Created);
		await created.WriteAsJsonAsync(result).ConfigureAwait(false);
		return created;
	}

	public sealed record BuchungsRequest
	{
		public string? Art { get; init; }
		public string? Datum { get; init; }
		public string? Bezeichnung { get; init; }
		public string? Kategorie { get; init; }
		public string? Person { get; init; }
		public double? Anzahl { get; init; }
		public double? Einzelpreis { get; init; }
		public double? Betrag { get; init; }
		public string? Zahlart { get; init; }
		public bool? Bezahlt { get; init; }
	}

	public sealed class Handler(IAbrechnungStore store, ILogger<Handler> logger)
	{
		private readonly IAbrechnungStore _store = store;
		private readonly ILogger<Handler> _logger = logger;

		public async Task<(EintragResult? Result, string? Error)> HandleAsync(BuchungsCommand command, CancellationToken cancellationToken)
		{
			var (entity, fehler) = AbrechnungValidierung.Erstelle(command);
			if (fehler is not null || entity is null)
			{
				return (null, fehler);
			}

			await _store.AddAsync(entity, cancellationToken).ConfigureAwait(false);
			_logger.LogInformation("Abrechnungsbuchung {Bezeichnung} gespeichert", entity.Bezeichnung);
			return (AbrechnungProjektion.VonBuchung(entity), null);
		}
	}
}
