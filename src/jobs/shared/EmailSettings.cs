using Microsoft.Extensions.Configuration;

namespace Jobs.Shared;

public static class EmailSettings
{
	/// <summary>Absender und Empfänger der Benachrichtigungsmails, oder <c>null</c>, wenn die E-Mail nicht eingerichtet ist.</summary>
	public static (string Sender, string[] Recipients)? Read(IConfiguration configuration)
	{
		string? sender = configuration[EnvironmentVariables.EmailSenderAddress];
		string[] recipients = (configuration[EnvironmentVariables.ReceiverEmailAddresses] ?? string.Empty)
			.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		return string.IsNullOrWhiteSpace(sender) || recipients.Length == 0 ? null : (sender, recipients);
	}
}
