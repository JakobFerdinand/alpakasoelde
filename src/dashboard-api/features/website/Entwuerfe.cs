using System.Security.Cryptography;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Azure.Storage.Blobs;

namespace DashboardApi.Features.Website;

public sealed record Revision<T>(string Id, int Version, string? Basis, T Inhalt, Autor Von,
	DateTimeOffset Am, string? Commit = null, bool Bestaetigt = false);

public interface IEntwuerfe<T>
{
	Task<List<Revision<T>>> Lesen(CancellationToken ct);
	Task Anhaengen(Revision<T> revision, CancellationToken ct);
	Task Bestaetigen(Revision<T> revision, CancellationToken ct);
	Task<bool> BildVorhanden(string path, CancellationToken ct);
	Task<string> BildSpeichern(byte[] jpeg, CancellationToken ct);
	Task<byte[]> BildLesen(string path, CancellationToken ct);
}

public sealed class AzureEntwuerfe<T>(TableServiceClient tables, BlobServiceClient blobs) : IEntwuerfe<T> where T : IWebInhalt<T>
{
	private readonly TableClient _table = tables.GetTableClient("websiteentwuerfe");
	private readonly BlobContainerClient _bilder = blobs.GetBlobContainerClient("website-entwuerfe");
	private static readonly string Partition = T.Bereich;

	public async Task<List<Revision<T>>> Lesen(CancellationToken ct)
	{
		await _table.CreateIfNotExistsAsync(ct);
		var result = new List<Revision<T>>();
		await foreach (var row in _table.QueryAsync<TableEntity>(r => r.PartitionKey == Partition, cancellationToken: ct))
			result.Add(JsonSerializer.Deserialize<Revision<T>>(row.GetString("Daten"))! with { Bestaetigt = row.GetBoolean("Bestaetigt") == true });
		return result;
	}

	private static TableEntity Zeile(Revision<T> revision) => new(Partition, $"{revision.Id}|{revision.Version:D9}");

	// Add, never upsert: concurrent writers of the same version cannot both succeed.
	public async Task Anhaengen(Revision<T> revision, CancellationToken ct)
	{
		var row = Zeile(revision);
		string json = JsonSerializer.Serialize(revision);
		if (json.Length > 32000) throw new Eingabefehler("Der Entwurf ist zu groß. Bitte Texte oder Bilderanzahl reduzieren.");
		row["Daten"] = json;
		await _table.AddEntityAsync(row, ct);
	}

	public async Task Bestaetigen(Revision<T> revision, CancellationToken ct)
	{
		var row = Zeile(revision);
		row["Bestaetigt"] = true;
		await _table.UpdateEntityAsync(row, ETag.All, TableUpdateMode.Merge, ct);
	}

	public async Task<string> BildSpeichern(byte[] jpeg, CancellationToken ct)
	{
		string name = Convert.ToHexStringLower(SHA256.HashData(jpeg)) + ".jpg";
		await _bilder.CreateIfNotExistsAsync(cancellationToken: ct);
		await _bilder.GetBlobClient(name).UploadAsync(BinaryData.FromBytes(jpeg), overwrite: true, cancellationToken: ct);
		return $"../../images/{Partition.ToLowerInvariant()}/{name}";
	}

	public async Task<bool> BildVorhanden(string path, CancellationToken ct) =>
		(await _bilder.GetBlobClient(Path.GetFileName(path)).ExistsAsync(ct)).Value;

	public async Task<byte[]> BildLesen(string path, CancellationToken ct) =>
		(await _bilder.GetBlobClient(Path.GetFileName(path)).DownloadContentAsync(ct)).Value.Content.ToArray();
}
