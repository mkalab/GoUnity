using GoServer.Data;
using GoServer.Hubs;
using GoServer.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<Database>();
builder.Services.AddSingleton<MatchmakingService>();
builder.Services.AddSingleton<GameStateService>();
builder.Services.AddSingleton<MatchRepository>();

// Scoped — KHÔNG Singleton, vì UserService (Scoped) được inject vào đây.
// Đăng ký Singleton sẽ throw lúc resolve do "captive dependency" (Scoped trong Singleton).
builder.Services.AddScoped<GoWebSocketHandler>();
builder.Services.AddScoped<UserService>();

builder.Services.AddCors(opt => opt.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseCors();
app.UseWebSockets();
app.MapControllers();

app.Map("/ws/game", async ctx =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    { ctx.Response.StatusCode = 400; return; }

    var ws      = await ctx.WebSockets.AcceptWebSocketAsync();
    var handler = ctx.RequestServices.GetRequiredService<GoWebSocketHandler>();
    await handler.HandleAsync(ctx, ws);
});

app.Run();