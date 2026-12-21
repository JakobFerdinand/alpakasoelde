namespace Jobs.Shared;

/// <summary>Queue names are a contract with the producers (website-api, dashboard-api) and with infrastructure/main.bicepparam.</summary>
public static class QueueNames
{
	public const string NewMessage = "new-message";

	/// <summary>Where the host moves a message of <see cref="NewMessage"/> after its last failed attempt.</summary>
	public const string NewMessagePoison = "new-message-poison";

	public const string TestPush = "test-push";
}
