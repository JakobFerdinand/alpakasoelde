using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Personen;

public sealed class SetPersonen(SetPersonen.Handler handler, ILogger<SetPersonen> logger)
{
	[Function("set-personen")]
	public async Task<HttpResponseData> Run(
		[HttpTrigger(AuthorizationLevel.Function, "put", Route = "personen")] HttpRequestData req)
	{
		var (payload, invalid) = await JsonBodyReader.ReadAsync<PersonenRequest>(req, "set-personen", logger).ConfigureAwait(false);
		if (invalid is not null) return invalid;
		if (payload is null)
			return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.BadRequest, "Bad Request", "Die Namen müssen angegeben werden.").ConfigureAwait(false);

		var (namen, fehler) = await handler.HandleAsync(payload.Namen ?? [], req.FunctionContext.CancellationToken).ConfigureAwait(false);
		if (fehler is not null)
		{
			bool bereits = fehler == Handler.BereitsEingerichtet;
			return await ProblemDetailsResponses.CreateAsync(req, bereits ? HttpStatusCode.Conflict : HttpStatusCode.BadRequest,
				bereits ? "Conflict" : "Bad Request", fehler).ConfigureAwait(false);
		}

		var response = req.CreateResponse(HttpStatusCode.OK);
		await response.WriteAsJsonAsync(namen).ConfigureAwait(false);
		return response;
	}

	public sealed record PersonenRequest
	{
		public List<string>? Namen { get; init; }
	}

	public sealed class Handler(IPersonenStore store)
	{
		public const int Anzahl = 2;
		internal const string BereitsEingerichtet = "Die Personen sind bereits eingerichtet und bleiben, weil Buchungen ihre Namen tragen.";

		/// <summary>Richtet die beiden Personen einmalig ein; Namen getrimmt, nicht leer, höchstens 100 Zeichen, verschieden.</summary>
		public async Task<(IReadOnlyList<string>? Namen, string? Fehler)> HandleAsync(IReadOnlyList<string> namen, CancellationToken cancellationToken)
		{
			string[] bereinigt = [.. namen.Select(name => name?.Trim() ?? string.Empty)];
			if (bereinigt.Length != Anzahl) return (null, $"Es braucht genau {Anzahl} Personen.");
			if (bereinigt.Any(name => name.Length == 0)) return (null, "Jede Person braucht einen Namen.");
			if (bereinigt.Any(name => name.Length > 100)) return (null, "Ein Name darf höchstens 100 Zeichen enthalten.");
			if (bereinigt.Distinct(StringComparer.OrdinalIgnoreCase).Count() != Anzahl) return (null, "Die Namen müssen verschieden sein.");

			if ((await store.GetNamenAsync(cancellationToken).ConfigureAwait(false)).Count > 0) return (null, BereitsEingerichtet);
			await store.AddAsync(bereinigt, cancellationToken).ConfigureAwait(false);
			return (bereinigt, null);
		}
	}
}
