using Azure.Data.Tables;
using Jobs.Features.Messages;
using Jobs.Features.Push;
using Jobs.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices(services =>
    {
        string connectionString = Environment.GetEnvironmentVariable(EnvironmentVariables.StorageConnection)
            ?? throw new InvalidOperationException("Environment variable 'StorageConnection' is not set.");
        services.AddSingleton(_ => new TableServiceClient(connectionString));

        services.AddScoped<ProcessNewMessage.Handler>();
        services.AddScoped<AlertPoisonMessage.Handler>();
        services.AddScoped<ProcessNewMessage.IMessageStore, ProcessNewMessage.TableMessageStore>();
        services.AddScoped<ProcessNewMessage.IEmailSender, ProcessNewMessage.EmailSender>();
        services.AddHttpClient<IMessageClassifier, DecisionMessageClassifier>();

        services.AddScoped<SendTestPush.Handler>();
        services.AddScoped<IPushAboStore, TablePushAboStore>();
        services.AddHttpClient<IPushSender, WebPushSender>();
    })
    .Build();

await host.RunAsync();
