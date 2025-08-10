using Microsoft.OpenApi.Models;
using DynamicConfig.Library;
using DynamicConfig.Library.Contracts;
using DynamicConfig.Library.Mongo;
using DynamicConfig.Library.Rabbit;
using DynamicConfig.Library.Models;
using Microsoft.AspNetCore.Mvc;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddEnvironmentVariables();

string mongoConn = Environment.GetEnvironmentVariable("MONGO_CONNECTION")
                   ?? "mongodb://localhost:27017";

string rabbitConn = Environment.GetEnvironmentVariable("RABBITMQ_CONNECTION")
                    ?? "amqp://guest:guest@localhost:5672";

string appName = Environment.GetEnvironmentVariable("APPLICATION_NAME")
                 ?? "SERVICE-A";

// register implementations
builder.Services.AddSingleton<IConfigRepository>(sp => new MongoConfigRepository(mongoConn));
builder.Services.AddSingleton<IRabbitSubscriber>(sp => new RabbitSubscriber(rabbitConn));
builder.Services.AddSingleton<ConfigurationReader>(sp =>
{
    var repo = sp.GetRequiredService<IConfigRepository>();
    var rabbit = sp.GetRequiredService<IRabbitSubscriber>();
    // ApplicationName ve refresh interval
    return new ConfigurationReader(appName, repo, rabbit, 5000);
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", async context =>
{
    await context.Response.SendFileAsync(Path.Combine("wwwroot", "ui", "index.html"));
});

// Static UI
app.UseDefaultFiles(new DefaultFilesOptions
{
    DefaultFileNames = new List<string> { "ui/index.html" }
});
app.UseStaticFiles();


// -------------------
// API ENDPOINTS
// -------------------

/// <summary>
/// Tüm aktif konfigürasyon kayıtlarını getirir.
/// Sadece geçerli <c>ApplicationName</c> için filtrelenmiş değerler döner.
/// </summary>
app.MapGet("/api/configs", ([FromServices] ConfigurationReader configReader) =>
{
    var configs = configReader.GetAllValues().ToList();
    return Results.Ok(configs);
});

/// <summary>
/// Yeni konfigürasyon kaydı ekler.
/// <para>Not: ApplicationName zorunlu olarak mevcut uygulama adı ile set edilir ve <c>IsActive</c> true yapılır.</para>
/// </summary>
app.MapPost("/api/configs", async ([FromServices] IConfigRepository repo,
                                   [FromBody] ConfigItem item,
                                   [FromServices] IConfiguration cfg,
                                   CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(item.Id))
        item.Id = Guid.NewGuid().ToString();

    // ApplicationName sabit atanıyor
    item.ApplicationName = appName;
    item.IsActive = true;

    await repo.InsertAsync(item, ct);

    PublishRabbitUpdate(cfg, item.ApplicationName, item.Name);

    return Results.Ok(item);
});

/// <summary>
/// 3Mevcut konfigürasyon kaydını günceller.
/// <para>Not: ApplicationName zorunlu olarak mevcut uygulama adı ile set edilir.</para>
/// </summary>
app.MapPut("/api/configs/{id}", async ([FromServices] IConfigRepository repo,
                                        string id,
                                        [FromBody] ConfigItem item,
                                        [FromServices] IConfiguration cfg,
                                        CancellationToken ct) =>
{
    item.Id = id;
    item.ApplicationName = appName; // güvenlik: kendi servisine ait olsun
    await repo.UpdateAsync(item, ct);

    PublishRabbitUpdate(cfg, item.ApplicationName, item.Name);

    return Results.Ok(item);
});

var www = Path.Combine(AppContext.BaseDirectory, "wwwroot");
Directory.CreateDirectory(www);

app.Run();


// -------------------
// RabbitMQ Publish Yardımcısı
// -------------------

/// <summary>
/// RabbitMQ'ya konfigürasyon güncelleme mesajı yayınlar.
/// </summary>
/// <param name="cfg">Uygulama konfigürasyonu</param>
/// <param name="applicationName">Güncellenen konfigürasyonun ait olduğu uygulama adı</param>
/// <param name="changedKey">Güncellenen konfigürasyonun anahtar adı</param>
void PublishRabbitUpdate(IConfiguration cfg, string applicationName, string changedKey)
{
    var rabbitUri = cfg["RabbitMqConnection"] ?? "amqp://guest:guest@localhost:5672";
    var factory = new ConnectionFactory { Uri = new Uri(rabbitUri) };
    using var conn = factory.CreateConnection();
    using var ch = conn.CreateModel();

    ch.QueueDeclare("config_updates", false, false, false, null);

    var msg = JsonSerializer.Serialize(new ConfigUpdateMessage
    {
        ApplicationName = applicationName,
        ChangedKey = changedKey
    });

    ch.BasicPublish("", "config_updates", null, Encoding.UTF8.GetBytes(msg));
}
