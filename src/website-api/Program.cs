using Azure.Data.Tables;
using Azure.Storage.Queues;
using WebsiteApi.Features.Messages;
using WebsiteApi.Features.PageViews;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WebsiteApi.Shared;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices(services =>
    {
        string connectionString = Environment.GetEnvironmentVariable(EnvironmentVariables.StorageConnection)
            ?? throw new InvalidOperationException("Environment variable 'StorageConnection' is not set.");
        services.AddSingleton(_ => new TableServiceClient(connectionString));
        services.AddScoped<SendMessage.Handler>();
        // The jobs app's queue trigger expects base64 messages (host.json: messageEncoding).
        services.AddSingleton(_ => new QueueServiceClient(connectionString, new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
        services.AddScoped<SendMessage.IMessageQueue, SendMessage.StorageMessageQueue>();
        services.AddScoped<PageView.Handler>();
        services.AddScoped<PageView.IPageViewWriteStore, PageView.TablePageViewStore>();
    })
    .Build();

await host.RunAsync();
