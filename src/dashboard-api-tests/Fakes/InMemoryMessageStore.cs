using Azure;
using DashboardApi.Features.Messages;
using dashboard_api.shared.entities;

namespace DashboardApi.Tests.Fakes;

/// <summary>
/// In-memory <see cref="IMessageStore"/> mit Tabellen-Semantik: Lesen und Schreiben kopieren, gelesen wird nach
/// RowKey geordnet, und jedes Schreiben vergibt wie Azure Table ein neues ETag und einen neuen Timestamp.
/// Die gesäten Zeilen behalten ihren Timestamp, damit Tests alte Nachrichten hinlegen können.
/// </summary>
internal sealed class InMemoryMessageStore : IMessageStore
{
	private readonly SortedDictionary<string, MessageEntity> _rows = new(StringComparer.Ordinal);
	private int _version;

	public InMemoryMessageStore(params MessageEntity[] seed)
	{
		foreach (MessageEntity message in seed)
		{
			MessageEntity row = Copy(message);
			row.ETag = NextETag();
			_rows.Add(row.RowKey, row);
		}
	}

	public Task<IReadOnlyList<MessageEntity>> GetAllAsync(CancellationToken cancellationToken)
		=> Task.FromResult<IReadOnlyList<MessageEntity>>([.. _rows.Values.Select(Copy)]);

	public Task<bool> SetReadAsync(string rowKey, bool read, CancellationToken cancellationToken)
	{
		if (!_rows.TryGetValue(rowKey, out MessageEntity? row))
		{
			return Task.FromResult(false);
		}

		row.IsRead = read;
		row.ReceivedAt ??= row.Timestamp;
		row.ETag = NextETag();
		row.Timestamp = DateTimeOffset.UtcNow;
		return Task.FromResult(true);
	}

	public Task<bool> DeleteAsync(string rowKey, CancellationToken cancellationToken)
		=> Task.FromResult(_rows.Remove(rowKey));

	private ETag NextETag() => new($"W/\"{++_version}\"");

	private static MessageEntity Copy(MessageEntity source) => new()
	{
		Name = source.Name,
		Email = source.Email,
		Phone = source.Phone,
		Message = source.Message,
		PrivacyPolicyAccepted = source.PrivacyPolicyAccepted,
		IsSpam = source.IsSpam,
		IsRead = source.IsRead,
		SpamUnsicher = source.SpamUnsicher,
		Anliegen = source.Anliegen,
		Dringend = source.Dringend,
		ReceivedAt = source.ReceivedAt,
		Timestamp = source.Timestamp,
		ETag = source.ETag,
		PartitionKey = source.PartitionKey,
		RowKey = source.RowKey,
	};
}
