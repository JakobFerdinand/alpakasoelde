using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Shared;

/// <summary>
/// Reads a JSON request body case-insensitively for the POST/PUT functions. Either the payload is set, or
/// <see cref="InvalidResponse"/> holds the ready 400 problem-details response for an unreadable body;
/// a payload is <c>null</c> when the body was JSON <c>null</c>, which the caller rejects with its own message.
/// </summary>
public static class JsonBodyReader
{
	public static async Task<(T? Payload, HttpResponseData? InvalidResponse)> ReadAsync<T>(
		HttpRequestData request,
		string functionName,
		ILogger logger,
		CancellationToken cancellationToken = default)
	{
		try
		{
			T? payload = await JsonSerializer.DeserializeAsync<T>(request.Body, new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true
			}, cancellationToken).ConfigureAwait(false);
			return (payload, null);
		}
		catch (Exception ex) when (ex is JsonException or FormatException)
		{
			logger.LogWarning(ex, $"Invalid JSON payload for {functionName}.");
			return (default, await ProblemDetailsResponses.CreateAsync(request, HttpStatusCode.BadRequest, "Bad Request", "Ungültiger Anfrageinhalt.").ConfigureAwait(false));
		}
	}
}
