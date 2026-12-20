using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Azure;
using Azure.Data.Tables;
using dashboard_api.shared.entities;

namespace DashboardApi.Features.Push;

public sealed record PushAboRequest(string? Endpoint, string? P256dh, string? Auth);

public interface IPushAboStore
{
	Task UpsertAsync(PushAboEntity abo, CancellationToken cancellationToken);

	Task<PushAboEntity?> GetAsync(string endpoint, CancellationToken cancellationToken);

	/// <summary>Löscht das Abo; ein fehlendes Abo ist kein Fehler.</summary>
	Task DeleteAsync(string endpoint, CancellationToken cancellationToken);
}

public sealed class TablePushAboStore(TableServiceClient tableServiceClient) : IPushAboStore
{
	private async Task<TableClient> TableAsync(CancellationToken cancellationToken)
	{
		TableClient table = tableServiceClient.GetTableClient("pushabos");
		await table.CreateIfNotExistsAsync(cancellationToken).ConfigureAwait(false);
		return table;
	}

	public async Task UpsertAsync(PushAboEntity abo, CancellationToken cancellationToken)
	{
		TableClient table = await TableAsync(cancellationToken).ConfigureAwait(false);
		await table.UpsertEntityAsync(abo, TableUpdateMode.Replace, cancellationToken).ConfigureAwait(false);
	}

	public async Task<PushAboEntity?> GetAsync(string endpoint, CancellationToken cancellationToken)
	{
		TableClient table = await TableAsync(cancellationToken).ConfigureAwait(false);
		var result = await table.GetEntityIfExistsAsync<PushAboEntity>(PushAbos.Partition, PushAbos.RowKeyFor(endpoint), cancellationToken: cancellationToken).ConfigureAwait(false);
		return result.HasValue ? result.Value : null;
	}

	public async Task DeleteAsync(string endpoint, CancellationToken cancellationToken)
	{
		TableClient table = await TableAsync(cancellationToken).ConfigureAwait(false);
		await table.DeleteEntityAsync(PushAbos.Partition, PushAbos.RowKeyFor(endpoint), ETag.All, cancellationToken).ConfigureAwait(false);
	}
}

public static partial class PushAbos
{
	public const string Partition = "PushPartition";
	private const int EndpointMaxLength = 2048;

	// Der Server ruft die Endpoint-Adresse selbst auf (SSRF): erlaubt sind nur die Push-Dienste der großen Hersteller.
	private static readonly string[] AllowedHosts = ["web.push.apple.com", "fcm.googleapis.com", "updates.push.services.mozilla.com"];
	private static readonly string[] AllowedHostSuffixes = [".notify.windows.com"];

	/// <summary>Der Endpoint enthält Zeichen, die in einem RowKey nicht erlaubt sind; der Hash nicht.</summary>
	public static string RowKeyFor(string endpoint)
		=> Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));

	public static bool IsAllowedEndpoint(string endpoint)
	{
		if (endpoint.Length > EndpointMaxLength) return false;
		if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri)) return false;
		if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)) return false;

		string host = uri.Host.ToLowerInvariant();
		return AllowedHosts.Contains(host) || AllowedHostSuffixes.Any(host.EndsWith);
	}

	/// <summary>Fehlertext oder <c>null</c>, wenn das Abo gültig ist (Schlüssel: 65 Byte P-256-Punkt und 16 Byte Auth, base64url).</summary>
	public static string? Validate(PushAboRequest? request)
	{
		if (request is null || string.IsNullOrWhiteSpace(request.Endpoint) || !IsAllowedEndpoint(request.Endpoint))
		{
			return "Unbekannter Push-Dienst.";
		}
		if (request.P256dh is null || request.P256dh.Length != 87 || !Base64Url().IsMatch(request.P256dh))
		{
			return "Ungültiger Geräteschlüssel.";
		}
		if (request.Auth is null || request.Auth.Length != 22 || !Base64Url().IsMatch(request.Auth))
		{
			return "Ungültiges Auth-Geheimnis.";
		}
		return null;
	}

	[GeneratedRegex("^[A-Za-z0-9_-]+$")]
	private static partial Regex Base64Url();
}
