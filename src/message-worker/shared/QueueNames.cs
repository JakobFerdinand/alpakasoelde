namespace MessageWorker.Shared;

/// <summary>Queue names are a contract with the producers (website-api, dashboard-api) and with infrastructure/main.bicepparam.</summary>
public static class QueueNames
{
	public const string NewMessage = "new-message";
	public const string TestPush = "test-push";
}
