using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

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

app.MapGet("/sessions", () => sessions.Keys.ToArray());

// Send a command to a connected game.
app.MapPost("/command/{sessionId}", async (string sessionId, HttpContext context) =>
{
    if (!sessions.TryGetValue(sessionId, out var socket) ||
        socket.State != WebSocketState.Open)
    {
        return Results.NotFound("Session not connected.");
    }

    using var reader = new StreamReader(context.Request.Body);
    string command = await reader.ReadToEndAsync();

    if (string.IsNullOrWhiteSpace(command) || command.Length > 2048)
        return Results.BadRequest("Invalid command.");

    byte[] data = Encoding.UTF8.GetBytes(command);

    await socket.SendAsync(
        new ArraySegment<byte>(data),
        WebSocketMessageType.Text,
        true,
        CancellationToken.None);

    return Results.Ok("Command sent.");
});

app.Run();
