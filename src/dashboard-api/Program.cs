using System.ClientModel;
using Azure.Core.Serialization;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using DashboardApi.Features.Alpakas;
using DashboardApi.Features.Assistant;
using DashboardApi.Features.Abrechnung;
using DashboardApi.Features.Gutscheine;
using DashboardApi.Features.Personen;
using DashboardApi.Features.Messages;
using DashboardApi.Features.PageViews;
using DashboardApi.Features.Push;
using DashboardApi.Features.Produkte;
using DashboardApi.Features.Website;
using DashboardApi.Shared;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenAI;
using OpenAI.Chat;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults(options =>
    {
        // Eine Schreibweise für alle Antworten: die Serializer-Optionen gelten für jedes
        // WriteAsJsonAsync, damit das Dashboard ohne Dual-Casing-Roh-Typen auskommt.
        options.Serializer = new JsonObjectSerializer(JsonSerialization.Options);
    })
    .ConfigureServices(services =>
    {
        string connectionString = Environment.GetEnvironmentVariable(EnvironmentVariables.StorageConnection)
            ?? throw new InvalidOperationException("Environment variable 'StorageConnection' is not set.");
        services.AddSingleton(_ => new TableServiceClient(connectionString));
        services.AddSingleton(_ => new BlobServiceClient(connectionString));

        services.AddScoped<AddAlpaka.Handler>();
        services.AddScoped<GetAlpakas.Handler>();
        services.AddScoped<GetAlpakaById.Handler>();
        services.AddScoped<UpdateAlpaka.Handler>();
        services.AddScoped<GetMessages.Handler>();
        services.AddScoped<GetOldMessageCount.Handler>();
        services.AddScoped<GetMessageStats.Handler>();
        services.AddScoped<DeleteMessage.Handler>();
        services.AddScoped<GetUnreadMessageCount.Handler>();
        services.AddScoped<SetMessageRead.Handler>();
        services.AddScoped<MarkAllMessagesRead.Handler>();
        services.AddScoped<GetPushConfig.Handler>();
        services.AddScoped<SubscribePush.Handler>();
        services.AddScoped<UnsubscribePush.Handler>();
        services.AddScoped<SendTestPush.Handler>();
        services.AddScoped<GetPageViewStats.Handler>();
        services.AddScoped<GetPageViewSessions.Handler>();
        services.AddScoped<GetGutscheine.Handler>();
        services.AddScoped<AddGutschein.Handler>();
        services.AddScoped<RedeemGutschein.Handler>();
        services.AddScoped<Assistant.Handler>();
        services.AddScoped<AssistantDatabase>();

        // Resolved lazily so a host without OpenAI settings still serves every other endpoint.
        services.AddSingleton<IChatClient>(sp =>
        {
            IConfiguration configuration = sp.GetRequiredService<IConfiguration>();
            string endpoint = Required(configuration, EnvironmentVariables.OpenAiEndpoint);
            string apiKey = Required(configuration, EnvironmentVariables.OpenAiApiKey);
            string deployment = Required(configuration, EnvironmentVariables.OpenAiAssistantDeployment);

            return new ChatClient(
                    model: deployment,
                    credential: new ApiKeyCredential(apiKey),
                    options: new OpenAIClientOptions { Endpoint = new Uri($"{endpoint.TrimEnd('/')}/openai/v1/") })
                .AsIChatClient()
                .AsBuilder()
                // The round cap lives on the function-invoking client, so it has to be applied here and the
                // agent told not to re-wrap (and thereby discard) it.
                .UseFunctionInvocation(configure: client => client.MaximumIterationsPerRequest = 6)
                .Build();
        });

        // Scoped: the tools depend on the scoped read handlers and collect this request's tool trace.
        services.AddScoped<AssistantTools>();
        services.AddScoped<AIAgent>(sp => new ChatClientAgent(
            sp.GetRequiredService<IChatClient>(),
            new ChatClientAgentOptions
            {
                Name = "alpaka-assistent",
                UseProvidedChatClientAsIs = true,
                ChatOptions = new ChatOptions
                {
                    Instructions = AssistantPrompt.SystemPrompt,
                    Tools = sp.GetRequiredService<AssistantTools>().All,
                    // gpt-6-luna is a reasoning model, and its reasoning tokens would be drawn from this budget; at 800 the
                    // predecessor spent the lot on a normal question and returned finish_reason 'length' and no text.
                    // 2000 stays as headroom for the reply itself.
                    MaxOutputTokens = 2000,
                    // Function tools only work with reasoning effort 'none' on the chat completions route this client
                    // uses; any other effort is rejected with a 400 and every question fails.
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.None },
                },
            }));

        services.AddScoped<AddAlpaka.IAlpakaWriteStore, AddAlpaka.TableAlpakaWriteStore>();
        services.AddScoped<AddAlpaka.IAlpakaImageStore, AddAlpaka.BlobAlpakaImageStore>();
        services.AddScoped<GetAlpakas.IAlpakaReadStore, GetAlpakas.TableAlpakaReadStore>();
        services.AddScoped<GetAlpakaById.IReadStore, GetAlpakaById.TableReadStore>();
        services.AddScoped<GetAlpakaById.IEventReadStore, GetAlpakaById.TableEventReadStore>();
        services.AddScoped<GetAlpakas.IImageUrlSigner, GetAlpakas.BlobImageUrlSigner>();
        services.AddScoped<UpdateAlpaka.IAlpakaUpdateStore, UpdateAlpaka.TableAlpakaUpdateStore>();
        services.AddScoped<UpdateAlpaka.IAlpakaImageReplacementStore, UpdateAlpaka.BlobAlpakaImageReplacementStore>();
        services.AddScoped<GetMessages.IReadStore, GetMessages.TableReadStore>();
        services.AddScoped<GetPageViewStats.IPageViewReadStore, GetPageViewStats.TablePageViewReadStore>();
        services.AddScoped<DeleteMessage.IStore, DeleteMessage.TableStore>();
        services.AddScoped<SetMessageRead.IStore, SetMessageRead.TableStore>();
        services.AddScoped<MarkAllMessagesRead.IStore, MarkAllMessagesRead.TableStore>();
        services.AddScoped<IPushAboStore, TablePushAboStore>();
        // The jobs app's queue trigger expects base64 messages (host.json: messageEncoding).
        services.AddSingleton(_ => new QueueServiceClient(connectionString, new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
        services.AddScoped<SendTestPush.IPushTestQueue, StoragePushTestQueue>();
        services.AddScoped<IGutscheinStore, TableGutscheinStore>();
        services.AddScoped<GetPersonen.Handler>();
        services.AddScoped<SetPersonen.Handler>();
        services.AddScoped<IPersonenStore, TablePersonenStore>();
        services.AddScoped<KassenVerknuepfungen>();
        services.AddScoped<GetAbrechnung.Handler>();
        services.AddScoped<AddAbrechnungEintrag.Handler>();
        services.AddScoped<UpdateAbrechnungEintrag.Handler>();
        services.AddScoped<DeleteAbrechnungEintrag.Handler>();
        services.AddScoped<SetGutscheinBarentnahme.Handler>();
        services.AddScoped<IAbrechnungStore, TableAbrechnungStore>();
        services.AddScoped<GetProdukte.Handler>();
        services.AddScoped<AddProdukt.Handler>();
        services.AddScoped<UpdateProdukt.Handler>();
        services.AddScoped<IProduktStore, TableProduktStore>();
        services.AddScoped(typeof(WebsiteEditor.Handler<>));
        services.AddScoped(typeof(IEntwuerfe<>), typeof(AzureEntwuerfe<>));
        services.AddHttpClient<IWebsiteGit<Veranstaltung>, WebsiteGit<Veranstaltung>>();
        services.AddHttpClient<IWebsiteGit<Unterseite>, WebsiteGit<Unterseite>>();
    })
    .Build();

await host.RunAsync();

static string Required(IConfiguration configuration, string name) =>
    configuration[name] is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Setting '{name}' is not configured; the assistant cannot run.");
