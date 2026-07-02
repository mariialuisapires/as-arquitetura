using System.Text.Json.Serialization;
using OmoriRelay.Server.Hubs;
using OmoriRelay.Server.Rooms;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR().AddJsonProtocol(options =>
{
    // Serialize FairyRole (and any future enums) as their string name (e.g. "Lumia"),
    // not the numeric value, so the TS client's string-union FairyRole type matches.
    options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddSingleton<RoomStore>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("NextDev", policy =>
        policy.WithOrigins("http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials());
});

var app = builder.Build();

app.UseCors("NextDev");
app.MapHub<GameHub>("/hubs/game");
app.MapGet("/health", () => Results.Ok("ok"));

app.Run();
