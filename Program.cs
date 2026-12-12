
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

app.UseWebSockets();

var sessions = new ConcurrentDictionary<string, WebSocket>();

app.MapGet("/", () => "Granny Remote Server Online");

app.Map("/connect", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    var sessionId = context.Request.Query["session"].ToString();

    if (string.IsNullOrWhiteSpace(sessionId))
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    sessions[sessionId] = socket;

    try
    {
        var buffer = new byte[1024];

        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Close)
                break;
        }
    }
    finally
    {
        sessions.TryRemove(sessionId, out _);
    }
});

app.MapGet("/sessions", () =>
    sessions.Keys.ToArray());

app.Run();
