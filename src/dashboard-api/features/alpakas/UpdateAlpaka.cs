using System.Net;
using dashboard_api.shared.entities;
using DashboardApi.Shared;
using HttpMultipartParser;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Alpakas;

public sealed class UpdateAlpaka
{
	private readonly Handler _handler;
	private readonly ILogger<UpdateAlpaka> _logger;

	public UpdateAlpaka(Handler handler, ILogger<UpdateAlpaka> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("update-alpaka")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "alpakas/{alpakaId}")] HttpRequestData req,
		string alpakaId)
	{
		if (string.IsNullOrWhiteSpace(alpakaId))
		{
			var badRequest = req.CreateResponse(HttpStatusCode.BadRequest);
			await badRequest.WriteStringAsync("Alpaka id is required.").ConfigureAwait(false);
			return badRequest;
		}

		var parsedFormBody = await MultipartFormDataParser.ParseAsync(req.Body).ConfigureAwait(false);
		string? name = parsedFormBody.GetParameterValue("name")?.Trim();
		string? geburtsdatum = parsedFormBody.GetParameterValue("geburtsdatum")?.Trim();
		FilePart? imageFile = parsedFormBody.Files.FirstOrDefault();

		AlpakaImagePayload? imagePayload = imageFile is { Data.Length: > 0 }
			? new AlpakaImagePayload(imageFile.Data, imageFile.FileName, imageFile.ContentType)
			: null;

		Response response = await _handler.HandleAsync(
			new Command(alpakaId, name ?? string.Empty, geburtsdatum ?? string.Empty, imagePayload),
			req.FunctionContext.CancellationToken);

		if (response.NotFound)
		{
			var notFound = req.CreateResponse(HttpStatusCode.NotFound);
			await notFound.WriteStringAsync("Alpaka not found.").ConfigureAwait(false);
			return notFound;
		}

		if (!response.IsValid)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", string.Join(" ", response.ValidationErrors!)).ConfigureAwait(false);
		}

		var result = response.Result!;
		var ok = req.CreateResponse(HttpStatusCode.OK);
		await ok.WriteAsJsonAsync(result).ConfigureAwait(false);
		return ok;
	}

	public sealed record Command(string Id, string Name, string Geburtsdatum, AlpakaImagePayload? Image);

	public sealed record Result(string Id, string Name, string Geburtsdatum, string? ImageUrl);

	public sealed record Response(Result? Result = null, IReadOnlyCollection<string>? ValidationErrors = null, bool NotFound = false)
	{
		public bool IsValid => ValidationErrors is null || ValidationErrors.Count == 0;
	}

	public sealed class Handler(IAlpakaStore store, ILogger<Handler> logger)
	{
		private readonly IAlpakaStore _store = store;
		private readonly ILogger<Handler> _logger = logger;

		private const int NameMaxLength = 100;

		public async Task<Response> HandleAsync(Command command, CancellationToken cancellationToken)
		{
			List<string> errors = [];
			if (string.IsNullOrWhiteSpace(command.Name))
			{
				errors.Add("Name");
			}
			if (string.IsNullOrWhiteSpace(command.Geburtsdatum))
			{
				errors.Add("Geburtsdatum");
			}
			if (errors.Count > 0)
			{
				return new Response(ValidationErrors: errors);
			}

			if (command.Name.Length > NameMaxLength)
			{
				return new Response(ValidationErrors: [$"Name exceeds {NameMaxLength} characters."]);
			}

			AlpakaEntity? existing = await _store.GetByIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
			if (existing is null)
			{
				return new Response(NotFound: true);
			}

			existing.Name = command.Name.Trim();
			existing.Geburtsdatum = command.Geburtsdatum.Trim();

			if (command.Image is not null)
			{
				try
				{
					existing.ImageUrl = await _store.StoreImageAsync(command.Image, existing.ImageUrl, cancellationToken).ConfigureAwait(false);
				}
				catch (InvalidOperationException ex)
				{
					return new Response(ValidationErrors: [ex.Message]);
				}
			}

			await _store.UpdateAsync(existing, existing.ETag, cancellationToken).ConfigureAwait(false);
			string? signedUrl = _store.SignedImageUrl(existing.ImageUrl);
			return new Response(new Result(existing.RowKey, existing.Name, existing.Geburtsdatum, signedUrl));
		}
	}
}
