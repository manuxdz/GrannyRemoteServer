using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;

namespace GrannyRemoteBot
{
    class Program
    {
        private static DiscordSocketClient client;
        private static readonly HttpClient http = new HttpClient();

        private const string ServerUrl =
            "https://granny-remote-server.onrender.com";

        // Your Discord user ID (owner only).
        private const ulong OwnerId = 1540549981918724106;

        static void Main(string[] args)
        {
            MainAsync().GetAwaiter().GetResult();
        }

        static async Task MainAsync()
        {
            System.Net.ServicePointManager.SecurityProtocol =
                System.Net.SecurityProtocolType.Tls12;

            string token =
                Environment.GetEnvironmentVariable("GRANNY_BOT_TOKEN");

            if (string.IsNullOrEmpty(token))
            {
                Console.WriteLine("Discord bot token not found!");
                return;
            }

            client = new DiscordSocketClient(
                new DiscordSocketConfig
                {
                    GatewayIntents =
                        GatewayIntents.Guilds |
                        GatewayIntents.GuildMessages |
                        GatewayIntents.MessageContent
                });

            client.Log += log =>
            {
                Console.WriteLine(log);
                return Task.CompletedTask;
            };

            client.MessageReceived += HandleMessage;

            await client.LoginAsync(TokenType.Bot, token);
            await client.StartAsync();

            Console.WriteLine("Granny Remote Bot connected!");

            await Task.Delay(-1);
        }

        private static async Task HandleMessage(SocketMessage message)
        {
            if (message.Author.IsBot || message.Author.Id != OwnerId)
                return;

            string content = message.Content;

            if (content == "!sessions")
            {
                try
                {
                    string result = await http.GetStringAsync(
                        ServerUrl + "/sessions");

                    await message.Channel.SendMessageAsync(
                        "Connected Granny sessions:\n```json\n" +
                        result + "\n```");
                }
                catch (Exception ex)
                {
                    await message.Channel.SendMessageAsync(
                        "Server error: " + ex.Message);
                }

                return;
            }

            if (content.StartsWith("!message "))
            {
                string[] parts = content.Split(new[] { ' ' }, 3);

                if (parts.Length < 3)
                {
                    await message.Channel.SendMessageAsync(
                        "Usage: !message CoolioPC Your message");
                    return;
                }

                await SendCommand(message, parts[1], "MESSAGE|" + parts[2]);
                return;
            }

            if (content.StartsWith("!nuke "))
            {
                string[] parts = content.Split(' ');

                if (parts.Length != 3 ||
                    !byte.TryParse(parts[2], out byte count) ||
                    count < 1 || count > 20)
                {
                    await message.Channel.SendMessageAsync(
                        "Usage: !nuke CoolioPC 1-20");
                    return;
                }

                await SendCommand(message, parts[1], "NUKE|" + count);
            }
        }

        private static async Task SendCommand(
            SocketMessage message,
            string session,
            string command)
        {
            try
            {
                string key =
                    Environment.GetEnvironmentVariable("GRANNY_REMOTE_KEY");

                if (string.IsNullOrEmpty(key))
                {
                    await message.Channel.SendMessageAsync(
                        "Remote key not configured.");
                    return;
                }

                var content = new StringContent(
                    command,
                    Encoding.UTF8,
                    "text/plain");

                using (var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    ServerUrl + "/command/" +
                    Uri.EscapeDataString(session)))
                {
                    request.Content = content;
                    request.Headers.Add("X-Remote-Key", key);

                    var response = await http.SendAsync(request);
                    string result =
                        await response.Content.ReadAsStringAsync();

                    await message.Channel.SendMessageAsync(
                        response.IsSuccessStatusCode
                            ? "Command sent to " + session + "."
                            : "Failed: " + result);
                }
            }
            catch (Exception ex)
            {
                await message.Channel.SendMessageAsync(
                    "Server error: " + ex.Message);
            }
        }
    }
}
