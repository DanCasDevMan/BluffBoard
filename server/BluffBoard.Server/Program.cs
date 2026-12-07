using System.Text.Json;
using System.Text.Json.Serialization;
using BluffBoard.Server.Game;
using BluffBoard.Server.Hubs;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PromptDeck>();
builder.Services.AddSingleton<RoomRegistry>();
builder.Services.AddSingleton<GameService>();
builder.Services.AddHostedService<IdleRoomCleaner>();

var app = builder.Build();

// In production the Angular build is copied into wwwroot, so one process serves both.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapHub<GameHub>("/hubs/game");
app.MapGet("/api/health", (RoomRegistry rooms) => Results.Ok(new { status = "ok", rooms = rooms.Count }));
app.MapFallbackToFile("index.html");

app.Run();
