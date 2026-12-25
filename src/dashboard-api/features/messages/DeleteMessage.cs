using System.Net;
using DashboardApi.Shared;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace DashboardApi.Features.Messages;

public sealed class DeleteMessage
{
    private readonly Handler _handler;
    private readonly ILogger<DeleteMessage> _logger;

    public DeleteMessage(Handler handler, ILogger<DeleteMessage> logger)
    {
        _handler = handler;
        _logger = logger;
    }

    [Function("delete-message")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "delete", Route = "messages/{rowKey}")] HttpRequestData req,
        string rowKey)
    {
        bool deleted = await _handler.HandleAsync(new Command(rowKey), req.FunctionContext.CancellationToken);
        if (!deleted)
        {
            return await ProblemDetailsResponses.CreateAsync(req, HttpStatusCode.NotFound, "Not Found", $"Message with id '{rowKey}' was not found.").ConfigureAwait(false);
        }

        return req.CreateResponse(HttpStatusCode.NoContent);
    }

    public sealed record Command(string RowKey);

    public sealed class Handler(IMessageStore store, ILogger<Handler> logger)
    {
        private readonly IMessageStore _store = store;
        private readonly ILogger<Handler> _logger = logger;

        public async Task<bool> HandleAsync(Command command, CancellationToken cancellationToken)
        {
            bool deleted = await _store.DeleteAsync(command.RowKey, cancellationToken).ConfigureAwait(false);
            if (!deleted)
            {
                _logger.LogWarning("Message with RowKey {RowKey} not found for deletion.", command.RowKey);
            }

            return deleted;
        }
    }
}
