using DashboardApi.Features.Abrechnung;
using DashboardApi.Features.Alpakas;
using DashboardApi.Features.Assistant;
using DashboardApi.Features.Gutscheine;
using DashboardApi.Features.Messages;
using DashboardApi.Features.PageViews;
using dashboard_api.shared.entities;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using AssistantFeature = DashboardApi.Features.Assistant.Assistant;

namespace DashboardApi.Tests.Fakes;

/// <summary>
/// Wires <see cref="AssistantTools"/> over in-memory stores and builds the agent exactly the way
/// <c>Program.cs</c> does, so the tool methods really execute — offline, deterministically, no network.
/// </summary>
internal sealed class AssistantFixture
{
	public List<PageViewEntity> PageViews { get; } = [];

	public List<MessageEntity> Messages { get; } = [];

	public List<GutscheinEntity> Gutscheine { get; } = [];

	public List<AlpakaEntity> Alpakas { get; } = [];

	/// <summary>Ereignisse sind Abrechnungs-Ausgaben mit Tierbezug und landen in der Abrechnung.</summary>
	public List<AbrechnungEntity> Ereignisse { get; } = [];

	public List<AbrechnungEntity> Buchungen { get; } = [];

	public RecordingImageUrlSigner Signer { get; } = new();

	public AssistantTools BuildTools()
	{
		MessageStore messages = new(Messages);
		PageViewStore pageViews = new(PageViews);
		InMemoryGutscheinStore gutscheine = new([.. Gutscheine]);
		AlpakaStore alpakas = new(Alpakas);
		InMemoryAbrechnungStore abrechnung = new([.. Buchungen, .. Ereignisse]);

		return new AssistantTools(
			new GetPageViewStats.Handler(pageViews),
			new GetPageViewSessions.Handler(pageViews),
			new GetMessageStats.Handler(messages),
			new GetOldMessageCount.Handler(messages),
			new GetGutscheine.Handler(gutscheine),
			new GetAbrechnung.Handler(Kasse.Fuer(abrechnung), gutscheine),
			new GetAlpakas.Handler(alpakas, Signer),
			new GetAlpakaById.Handler(alpakas, Signer, new EreignisReadStore(abrechnung)),
			new AssistantDatabase(pageViews, messages, gutscheine, alpakas, new GetAbrechnung.Handler(Kasse.Fuer(abrechnung), gutscheine)));
	}

	/// <summary>Mirrors the registration in <c>Program.cs</c>, including the iteration cap and its guard.</summary>
	public static AIAgent BuildAgent(IChatClient chatClient, AssistantTools tools, int maximumIterations = 6) =>
		new ChatClientAgent(
			chatClient
				.AsBuilder()
				.UseFunctionInvocation(configure: client => client.MaximumIterationsPerRequest = maximumIterations)
				.Build(),
			new ChatClientAgentOptions
			{
				Name = "alpaka-assistent",
				UseProvidedChatClientAsIs = true,
				ChatOptions = new ChatOptions
				{
					Instructions = AssistantPrompt.SystemPrompt,
					Tools = tools.All,
					MaxOutputTokens = 2000,
					Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low },
				},
			});

	public static AssistantFeature.Handler BuildHandler(AIAgent agent, AssistantTools tools) =>
		new(agent, tools, NullLogger<AssistantFeature.Handler>.Instance);

	public static AlpakaEntity Alpaka(string id, string name, string? imageUrl = null, string birthday = "2019-04-01") => new()
	{
		Name = name,
		Geburtsdatum = birthday,
		ImageUrl = imageUrl,
		RowKey = id
	};

	/// <summary>
	/// Baut ein Ereignis als Abrechnungs-Ausgabe mit Tierbezug: Betrag 0 ist ein
	/// reines Ereignis ohne Kosten.
	/// </summary>
	public static AbrechnungEntity Ereignis(string alpakaId, string rowKey, string eventType, DateTimeOffset eventDate, double? cost = null, string? notiz = null) => new()
	{
		RowKey = rowKey,
		Art = "ausgabe",
		Datum = eventDate,
		Bezeichnung = eventType,
		Notiz = notiz,
		AlpakaIds = alpakaId,
		Anzahl = 1,
		Einzelpreis = cost ?? 0,
		Betrag = cost ?? 0,
		Bezahlt = true
	};

	public static MessageEntity Message(int daysAgo, bool isSpam = false) => new()
	{
		Name = "Anna",
		Email = "anna@example.at",
		Phone = "+43 660 1234567",
		Message = "Wir wollen wandern.",
		IsSpam = isSpam,
		Timestamp = DateTimeOffset.UtcNow.AddDays(-daysAgo),
		RowKey = $"m-{daysAgo}-{(isSpam ? "s" : "l")}"
	};

	private sealed class PageViewStore(List<PageViewEntity> entities) : GetPageViewStats.IPageViewReadStore
	{
		public Task<IReadOnlyList<PageViewEntity>> GetAllAsync(CancellationToken cancellationToken)
			=> Task.FromResult<IReadOnlyList<PageViewEntity>>(entities);
	}

	private sealed class MessageStore(List<MessageEntity> entities) : GetMessages.IReadStore
	{
		public Task<IReadOnlyList<MessageEntity>> GetAllAsync(CancellationToken cancellationToken)
			=> Task.FromResult<IReadOnlyList<MessageEntity>>(entities);
	}

	private sealed class AlpakaStore(List<AlpakaEntity> entities) : GetAlpakas.IAlpakaReadStore, GetAlpakaById.IReadStore
	{
		public Task<IReadOnlyList<AlpakaEntity>> GetAllAsync(CancellationToken cancellationToken)
			=> Task.FromResult<IReadOnlyList<AlpakaEntity>>(entities);

		public Task<AlpakaEntity?> GetByIdAsync(string id, CancellationToken cancellationToken)
			=> Task.FromResult(entities.Find(entity => entity.RowKey == id));
	}

	/// <summary>Liest die Ereignisse eines Alpakas aus der Abrechnung, so wie es die Tabelle tut.</summary>
	private sealed class EreignisReadStore(InMemoryAbrechnungStore store) : GetAlpakaById.IEventReadStore
	{
		public Task<IReadOnlyList<AbrechnungEntity>> GetByAlpakaIdAsync(string alpakaId, CancellationToken cancellationToken)
			=> Task.FromResult<IReadOnlyList<AbrechnungEntity>>([.. store.Entities
				.Where(entity => AbrechnungProjektion.AlpakaIdListe(entity.AlpakaIds)
					.Contains(alpakaId, StringComparer.OrdinalIgnoreCase))]);
	}
}
