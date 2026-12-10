using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Produkte;

public sealed class AddProdukt
{
	private readonly Handler _handler;
	private readonly ILogger<AddProdukt> _logger;

	public AddProdukt(Handler handler, ILogger<AddProdukt> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("add-produkt")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = "produkte")] HttpRequestData req)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<ProduktRequest>(req, "add-produkt", _logger).ConfigureAwait(false);
		if (invalid is not null)
		{
			return invalid;
		}

		if (payload is null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Ein Produkt muss angegeben werden.").ConfigureAwait(false);
		}

		ProduktCommand command = payload.ToCommand();

		var (result, error) = await _handler.HandleAsync(command, req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (error is not null)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", error).ConfigureAwait(false);
		}

		var created = req.CreateResponse(HttpStatusCode.Created);
		await created.WriteAsJsonAsync(result).ConfigureAwait(false);
		return created;
	}

	public sealed class Handler(IProduktStore store, ILogger<Handler> logger)
	{
		private readonly IProduktStore _store = store;
		private readonly ILogger<Handler> _logger = logger;

		public async Task<(ProduktResult? Result, string? Error)> HandleAsync(ProduktCommand command, CancellationToken cancellationToken)
		{
			var (entity, fehler) = ProduktValidierung.Erstelle(command);
			if (fehler is not null || entity is null)
			{
				return (null, fehler);
			}

			string? duplikat = ProduktValidierung.DuplikatFehler(
				await _store.GetAllAsync(cancellationToken).ConfigureAwait(false),
				entity.Name,
				eigeneId: null);
			if (duplikat is not null)
			{
				return (null, duplikat);
			}

			await _store.AddAsync(entity, cancellationToken).ConfigureAwait(false);
			_logger.LogInformation("Produkt {Name} gespeichert", entity.Name);
			return (ProduktProjektion.VonProdukt(entity), null);
		}
	}
}
