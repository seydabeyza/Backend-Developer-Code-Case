using DynamicConfig.Library.Contracts;
using DynamicConfig.Library.Models;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

namespace DynamicConfig.Library.Rabbit;

/// <summary>
/// RabbitMQ üzerinden yapýlandýrma güncellemelerini dinleyen sýnýf.
/// Yeni konfigürasyon deðiþiklik mesajlarýný <see cref="OnConfigUpdatedAsync"/> olayý ile yayar.
/// </summary>
public class RabbitSubscriber : IRabbitSubscriber
{
    private readonly IConnection _connection;
    private readonly IModel _channel;

    /// Konfigürasyon güncelleme mesajý alýndýðýnda tetiklenen olay.
    /// Mesaj <see cref="ConfigUpdateMessage"/> tipinde olur.
    public event Func<ConfigUpdateMessage, Task>? OnConfigUpdatedAsync;

    /// <summary>
    /// Yeni bir RabbitMQ abonesi oluþturur ve belirtilen kuyruktan mesaj dinlemeye baþlar.
    /// </summary>
    /// <param name="rabbitUri">RabbitMQ baðlantý URI'si (örn: amqp://guest:guest@localhost:5672).</param>
    /// <param name="queueName">Dinlenecek kuyruk adý. Varsayýlan "config_updates".</param>
    public RabbitSubscriber(string rabbitUri, string queueName = "config_updates")
    {
        var factory = new ConnectionFactory { Uri = new Uri(rabbitUri) };
        _connection = factory.CreateConnection();
        _channel = _connection.CreateModel();

        // Kuyruðu oluþtur (yoksa oluþturulur)
        _channel.QueueDeclare(
            queue: queueName,
            durable: false,
            exclusive: false,
            autoDelete: false,
            arguments: null
        );

        var consumer = new EventingBasicConsumer(_channel);

        // Mesaj geldiðinde tetiklenecek olay
        consumer.Received += async (s, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            try
            {
                // JSON'u ConfigUpdateMessage'a dönüþtür
                var msg = JsonSerializer.Deserialize<ConfigUpdateMessage>(json);
                if (msg != null && OnConfigUpdatedAsync != null)
                {
                    await OnConfigUpdatedAsync.Invoke(msg).ConfigureAwait(false);
                }
            }
            catch
            {
               
            }
        };

        // RabbitMQ'dan mesajlarý alma baþla
        _channel.BasicConsume(
            queue: queueName,
            autoAck: true,
            consumer: consumer
        );
    }

    /// <summary>
    /// RabbitMQ kanalýný ve baðlantýsýný kapatýr.
    /// </summary>
    public void Dispose()
    {
        try { _channel?.Close(); } catch { }
        try { _connection?.Close(); } catch { }
    }
}