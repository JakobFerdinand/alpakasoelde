using System.Net;
using System.Text.Json;
using System.Web;
using Azure.Storage.Queues;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace WebsiteApi.Features.Messages;

public sealed class SendMessage
{
	private readonly Handler _handler;
	private readonly ILogger<SendMessage> _logger;

	public SendMessage(Handler handler, ILogger<SendMessage> logger)
	{
		_handler = handler;
		_logger = logger;
	}

	[Function("send-message")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Anonymous, "post")] HttpRequestData req,
		FunctionContext context)
	{
		string? body = await new StreamReader(req.Body).ReadToEndAsync().ConfigureAwait(false);
		_logger.LogInformation("Received data: {Body}", body);

		var parsedForm = HttpUtility.ParseQueryString(body);
		string? name = parsedForm["name"]?.Trim();
		string? email = parsedForm["email"]?.Trim();
		string? messageContent = parsedForm["message"]?.Trim();
		string? phone = parsedForm["phone"]?.Trim();

		var (result, validation) = await _handler.HandleAsync(new Command(name ?? string.Empty, email ?? string.Empty, messageContent ?? string.Empty, phone ?? string.Empty), req.FunctionContext.CancellationToken);
		if (validation is not null)
		{
			_logger.LogWarning("Form submission validation failed: {Detail}", validation.Detail);
			var badRequestResponse = req.CreateResponse(HttpStatusCode.BadRequest);
			await badRequestResponse.WriteAsJsonAsync(new
			{
				title = "Bad Request",
				status = (int)HttpStatusCode.BadRequest,
				detail = validation.Detail
			}).ConfigureAwait(false);
			return badRequestResponse;
		}

		var response = req.CreateResponse(HttpStatusCode.SeeOther);
		response.Headers.Add("Location", result!.RedirectLocation);
		return response;
	}

	public sealed record Command(string Name, string Email, string Message, string Phone);

	public sealed record Result(string RedirectLocation);

	public sealed record ValidationProblem(IReadOnlyCollection<string> Errors, string Detail);

	/// <summary>Vertrag mit dem <c>message-worker</c> (Queue <c>new-message</c>): dieselben JSON-Namen wie dort.</summary>
	public sealed record NewMessage(string Id, string Name, string Email, string? Phone, string Message);

	public interface IMessageQueue
	{
		Task EnqueueAsync(NewMessage message, CancellationToken cancellationToken);
	}

	public sealed class StorageMessageQueue(QueueServiceClient queueServiceClient) : IMessageQueue
	{
		private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

		public async Task EnqueueAsync(NewMessage message, CancellationToken cancellationToken)
		{
			QueueClient queue = queueServiceClient.GetQueueClient("new-message");
			await queue.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
			await queue.SendMessageAsync(JsonSerializer.Serialize(message, JsonOptions), cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// Prüft die Eingabe und reiht sie ein. Spam-Prüfung, Speichern, E-Mail und Push übernimmt der
	/// <c>message-worker</c>; die Queue hält die Nachricht, auch wenn er gerade nicht läuft.
	/// </summary>
	public sealed class Handler(IMessageQueue queue)
	{
		private const int NameMaxLength = 100;
		private const int EmailMaxLength = 254;
		private const int PhoneMaxLength = 30;
		private const int MessageMaxLength = 2000;

		public async Task<(Result? Result, ValidationProblem? Validation)> HandleAsync(Command command, CancellationToken cancellationToken)
		{
			List<string> missingFields = [];
			if (string.IsNullOrWhiteSpace(command.Name)) missingFields.Add("Name");
			if (string.IsNullOrWhiteSpace(command.Email)) missingFields.Add("Email");
			if (string.IsNullOrWhiteSpace(command.Message)) missingFields.Add("Message");

			if (missingFields.Count > 0)
			{
				return (null, new ValidationProblem(missingFields, $"{string.Join(", ", missingFields)} are required fields and must be provided."));
			}

			List<string> errors = [];
			if (command.Name.Length > NameMaxLength) errors.Add($"Name exceeds {NameMaxLength} characters.");
			if (command.Email.Length > EmailMaxLength) errors.Add($"Email exceeds {EmailMaxLength} characters.");
			if (!string.IsNullOrEmpty(command.Phone) && command.Phone.Length > PhoneMaxLength) errors.Add($"Phone exceeds {PhoneMaxLength} characters.");
			if (command.Message.Length > MessageMaxLength) errors.Add($"Message exceeds {MessageMaxLength} characters.");

			if (errors.Count > 0)
			{
				return (null, new ValidationProblem(errors, string.Join(" ", errors)));
			}

			await queue.EnqueueAsync(new NewMessage(
				Guid.NewGuid().ToString(),
				command.Name.Trim(),
				command.Email.Trim(),
				string.IsNullOrEmpty(command.Phone) ? null : command.Phone.Trim(),
				command.Message.Trim()), cancellationToken).ConfigureAwait(false);

			return (new Result("/nachricht-gesendet"), null);
		}
	}
}
