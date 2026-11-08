using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("FixedWindowPolicy", opt =>
    {
        opt.Window = TimeSpan.FromSeconds(10);
        opt.PermitLimit = 100;
        opt.QueueLimit = 10;
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });

    options.AddSlidingWindowLimiter("SlidingWindowPolicy", opt =>
    {
        opt.Window = TimeSpan.FromSeconds(10);
        opt.SegmentsPerWindow = 5;
        opt.PermitLimit = 300;
        opt.QueueLimit = 20;
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowTauriClients", policy =>
    {
        policy.SetIsOriginAllowed(origin => true)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

app.UseCors("AllowTauriClients");
app.UseRateLimiter();

app.Use(async (context, next) =>
{
    if (!context.Request.Headers.ContainsKey("X-Correlation-Id"))
    {
        context.Request.Headers["X-Correlation-Id"] = Guid.NewGuid().ToString("N");
    }

    if (context.Request.Headers.TryGetValue("Authorization", out var authHeader))
    {
        var token = authHeader.ToString().Replace("Bearer ", "").Trim();
        if (!string.IsNullOrEmpty(token))
        {
            if (token.StartsWith("driver", StringComparison.OrdinalIgnoreCase))
            {
                context.Request.Headers["X-User-Id"] = token;
                context.Request.Headers["X-User-Role"] = "DRIVER";
            }
            else
            {
                context.Request.Headers["X-User-Id"] = token;
                context.Request.Headers["X-User-Role"] = "RIDER";
            }
        }
    }

    await next();
});

app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    gateway = "YARP API Gateway (.NET)",
    version = "1.0.0",
    routes = new[] { "/api/trips/**", "/api/matching/**", "/api/payments/**" },
    timestamp = DateTime.UtcNow
}));

app.MapReverseProxy();

app.Run();
