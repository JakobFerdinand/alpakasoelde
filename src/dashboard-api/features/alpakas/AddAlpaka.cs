using System.Net;
using dashboard_api.shared.entities;
using DashboardApi.Shared;
using HttpMultipartParser;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Alpakas;

public sealed class AddAlpaka
{
	private readonly Handler _handler;
	private readonly ILogger<AddAlpaka> _logger;

	public AddAlpaka(Handler handler, ILogger<AddAlpaka> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("add-alpaka")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = "alpakas")] HttpRequestData req)
	{
		var parsedFormBody = await HttpMultipartParser.MultipartFormDataParser.ParseAsync(req.Body).ConfigureAwait(false);

		string? name = parsedFormBody.GetParameterValue("name")?.Trim();
		string? geburtsdatum = parsedFormBody.GetParameterValue("geburtsdatum")?.Trim();
		var imageFile = parsedFormBody.Files.FirstOrDefault();

		AlpakaImagePayload? imagePayload = imageFile is { Data.Length: > 0 }
			? new AlpakaImagePayload(imageFile.Data, imageFile.FileName, imageFile.ContentType)
			: null;

		Response response = await _handler.HandleAsync(
			new Command(name ?? string.Empty, geburtsdatum ?? string.Empty, imagePayload),
			req.FunctionContext.CancellationToken);

		if (!response.IsValid)
		{
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", string.Join(" ", response.ValidationErrors!)).ConfigureAwait(false);
		}

		var result = response.Result!;
		var seeOther = req.CreateResponse(HttpStatusCode.SeeOther);
		seeOther.Headers.Add("Location", "/");
		await seeOther.WriteAsJsonAsync(result).ConfigureAwait(false);
		return seeOther;
	}

	public sealed record Command(string Name, string Geburtsdatum, AlpakaImagePayload? Image);

	public sealed record Result(string Id, string Name, string Geburtsdatum, string? ImageUrl);

	public sealed record Response(Result? Result = null, IReadOnlyCollection<string>? ValidationErrors = null)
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
				return new Response(ValidationErrors: [
					$"Name exceeds {NameMaxLength} characters."
				]);
			}

			string? imageUrl = null;
			if (command.Image is { })
			{
				if (command.Image.Content.Length > AlpakaImagePayload.MaxBytes)
				{
					return new Response(ValidationErrors: [AlpakaImagePayload.TooLargeMessage]);
				}

				// Ein nicht unterstütztes Bild lässt das Alpaka ohne Bild entstehen, statt die Anfrage scheitern zu lassen.
				if (command.Image.IsSupportedType)
				{
					imageUrl = await _store.StoreImageAsync(command.Image, null, cancellationToken).ConfigureAwait(false);
				}
				else
				{
					_logger.LogWarning("Unsupported image file type: {Extension}", command.Image.Extension);
				}
			}

			AlpakaEntity entity = new()
			{
				Name = command.Name.Trim(),
				Geburtsdatum = command.Geburtsdatum.Trim(),
				ImageUrl = imageUrl
			};

			await _store.AddAsync(entity, cancellationToken).ConfigureAwait(false);
			_logger.LogInformation("Alpaka {Name} added with id {Id}", entity.Name, entity.RowKey);
			return new Response(new Result(entity.RowKey, entity.Name, entity.Geburtsdatum, entity.ImageUrl));
		}
	}
}
