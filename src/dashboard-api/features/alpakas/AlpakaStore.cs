using Azure;
using Azure.Data.Tables;
using Azure.Storage;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using dashboard_api.shared.entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Alpakas;

/// <summary>Ein hochgeladenes Alpaka-Bild; Typ- und Größenregeln des Speichers stehen hier einmal.</summary>
public sealed record AlpakaImagePayload(Stream Content, string FileName, string ContentType)
{
	public const long MaxBytes = 15 * 1024 * 1024;
	public const string TooLargeMessage = "Image file exceeds the maximum allowed size of 15MB.";
	public const string UnsupportedMessage = "Unsupported image file type. Only .png, .jpg or .jpeg is allowed.";

	private static readonly HashSet<string> AllowedExtensions = [".png", ".jpg", ".jpeg"];

	public string Extension => Path.GetExtension(FileName).ToLowerInvariant();

	public bool IsSupportedType => AllowedExtensions.Contains(Extension);
}

/// <summary>
/// Der eine Zugang zu Alpakas: die Tabelle <c>alpakas</c> samt Bildern im Blob-Container <c>alpakas</c>.
/// Gespeichert wird die rohe Blob-Url; nach außen gehen nur kurzlebige signierte Urls (<see cref="SignedImageUrl"/>).
/// </summary>
public interface IAlpakaStore
{
	Task<IReadOnlyList<AlpakaEntity>> GetAllAsync(CancellationToken cancellationToken);
	Task<AlpakaEntity?> GetByIdAsync(string id, CancellationToken cancellationToken);
	Task AddAsync(AlpakaEntity entity, CancellationToken cancellationToken);
	Task UpdateAsync(AlpakaEntity entity, ETag etag, CancellationToken cancellationToken);

	/// <summary>Lädt das Bild hoch und löscht, falls angegeben, das ersetzte. Wirft <see cref="InvalidOperationException"/> bei zu großem oder nicht unterstütztem Bild.</summary>
	Task<string?> StoreImageAsync(AlpakaImagePayload image, string? replacingUrl, CancellationToken cancellationToken);

	/// <summary>Lesbare, kurz gültige Url zu einem gespeicherten Bild; null ohne Bild.</summary>
	string? SignedImageUrl(string? storedUrl);
}

public sealed class AzureAlpakaStore(
	TableServiceClient tableServiceClient,
	BlobServiceClient blobServiceClient,
	IConfiguration configuration,
	ILogger<AzureAlpakaStore> logger) : IAlpakaStore
{
	private const string Name = "alpakas";
	private const string Partition = "AlpakaPartition";
	private static readonly TimeSpan SasLifetime = TimeSpan.FromMinutes(30);

	private TableClient Table => tableServiceClient.GetTableClient(Name);

	private BlobContainerClient Container => blobServiceClient.GetBlobContainerClient(Name);

	public Task<IReadOnlyList<AlpakaEntity>> GetAllAsync(CancellationToken cancellationToken)
	{
		var entities = Table.Query<AlpakaEntity>().OrderBy(a => a.Name).ToList();
		return Task.FromResult<IReadOnlyList<AlpakaEntity>>(entities);
	}

	public async Task<AlpakaEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
	{
		try
		{
			var response = await Table.GetEntityAsync<AlpakaEntity>(Partition, id, cancellationToken: cancellationToken).ConfigureAwait(false);
			return response.Value;
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			return null;
		}
	}

	public Task AddAsync(AlpakaEntity entity, CancellationToken cancellationToken)
		=> Table.AddEntityAsync(entity, cancellationToken);

	public Task UpdateAsync(AlpakaEntity entity, ETag etag, CancellationToken cancellationToken)
		=> Table.UpdateEntityAsync(entity, etag, TableUpdateMode.Replace, cancellationToken);

	public async Task<string?> StoreImageAsync(AlpakaImagePayload image, string? replacingUrl, CancellationToken cancellationToken)
	{
		if (image.Content.Length > AlpakaImagePayload.MaxBytes)
		{
			throw new InvalidOperationException(AlpakaImagePayload.TooLargeMessage);
		}

		if (!image.IsSupportedType)
		{
			throw new InvalidOperationException(AlpakaImagePayload.UnsupportedMessage);
		}

		BlobContainerClient container = Container;
		await container.CreateIfNotExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

		BlobClient blob = container.GetBlobClient($"{Guid.NewGuid()}{image.Extension}");
		await blob.UploadAsync(image.Content, new BlobHttpHeaders { ContentType = image.ContentType }, cancellationToken: cancellationToken)
			.ConfigureAwait(false);

		if (!string.IsNullOrWhiteSpace(replacingUrl))
		{
			string oldName = BlobName(replacingUrl);
			try
			{
				await container.GetBlobClient(oldName).DeleteIfExistsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
			}
			catch (RequestFailedException ex)
			{
				logger.LogWarning(ex, "Failed to delete old alpaka image blob {BlobName}.", oldName);
			}
		}

		return blob.Uri.ToString();
	}

	public string? SignedImageUrl(string? storedUrl)
	{
		if (string.IsNullOrWhiteSpace(storedUrl))
		{
			return null;
		}

		string accountName = configuration[Shared.EnvironmentVariables.StorageAccountName]
			?? throw new InvalidOperationException("Environment variable 'AZURE_STORAGE_ACCOUNT_NAME' is not set.");
		string accountKey = configuration[Shared.EnvironmentVariables.StorageAccountKey]
			?? throw new InvalidOperationException("Environment variable 'AZURE_STORAGE_ACCOUNT_KEY' is not set.");

		string blobName = BlobName(storedUrl);
		BlobContainerClient container = Container;
		BlobSasBuilder sasBuilder = new()
		{
			BlobContainerName = container.Name,
			BlobName = blobName,
			Resource = "b",
			ExpiresOn = DateTimeOffset.UtcNow.Add(SasLifetime),
		};
		sasBuilder.SetPermissions(BlobSasPermissions.Read);

		string sasToken = sasBuilder.ToSasQueryParameters(new StorageSharedKeyCredential(accountName, accountKey)).ToString();
		return $"{container.GetBlobClient(blobName).Uri}?{sasToken}";
	}

	private static string BlobName(string url) => Path.GetFileName(new Uri(url).AbsolutePath);
}
