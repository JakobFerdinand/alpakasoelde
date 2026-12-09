using System.Net;
using System.Text.Json;
using dashboard_api.shared.entities;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Produkte;

public sealed class UpdateProdukt
{
	private readonly Handler _handler;
	private readonly ILogger<UpdateProdukt> _logger;

	public UpdateProdukt(Handler handler, ILogger<UpdateProdukt> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("update-produkt")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "produkte/{id}")] HttpRequestData req,
		string id)
	{
		ProduktRequest? payload;
		try
		{
			payload = await JsonSerializer.DeserializeAsync<ProduktRequest>(req.Body, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}).ConfigureAwait(false);
		}
		catch (JsonException ex)
		{
			_logger.LogWarning(ex, "Invalid JSON payload for update-produkt.");
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Ungültiger Anfrageinhalt.").ConfigureAwait(false);
		}

		if (payload is null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Ein Produkt muss angegeben werden.").ConfigureAwait(false);
		}

		ProduktCommand command = new(
			payload.Name ?? string.Empty,
			payload.Preis,
			payload.SortimentAus);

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
	public sealed record ProduktRequest
	{
		public string? Name { get; init; }
		public double? Preis { get; init; }
		public string? SortimentAus { get; init; }
	}

	public sealed class Handler(IProduktStore store, ILogger<Handler> logger)
	{
		internal const string NichtGefunden = "Das Produkt wurde nicht gefunden.";

		private readonly IProduktStore _store = store;
		private readonly ILogger<Handler> _logger = logger;

		public async Task<(ProduktResult? Result, string? Error)> HandleAsync(Command command, ProduktCommand produkt, CancellationToken cancellationToken)
		{
			ProduktEntity? existing = await _store.GetByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
			if (existing is null)
			{
				return (null, NichtGefunden);
			}

			var (entity, fehler) = ProduktValidierung.Erstelle(produkt);
			if (fehler is not null || entity is null)
			{
				return (null, fehler);
			}

			string? duplikat = ProduktValidierung.DuplikatFehler(
				await _store.GetAllAsync(cancellationToken).ConfigureAwait(false),
				entity.Name,
				existing.RowKey);
			if (duplikat is not null)
			{
				return (null, duplikat);
			}

			entity.PartitionKey = existing.PartitionKey;
			entity.RowKey = existing.RowKey;
			entity.Timestamp = existing.Timestamp;
			entity.ETag = existing.ETag;

			await _store.UpdateAsync(entity, cancellationToken).ConfigureAwait(false);
			_logger.LogInformation("Produkt {Id} aktualisiert", command.Id);
			return (ProduktProjektion.VonProdukt(entity), null);
		}
	}
}
