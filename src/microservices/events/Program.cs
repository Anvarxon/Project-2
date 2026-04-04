using System.Text.Json;
using System.Text.Json.Serialization;
using Confluent.Kafka;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<KafkaOptions>(builder.Configuration);
builder.Services.AddSingleton<KafkaEventPublisher>();
builder.Services.AddHostedService<KafkaEventConsumer>();

var app = builder.Build();

app.MapGet("/api/events/health", () => Results.Ok(new { status = true }));

app.MapPost("/api/events/movie", async (
    MovieEventRequest request,
    KafkaEventPublisher publisher,
    CancellationToken cancellationToken) =>
{
    var envelope = EventEnvelope.Create("movie", request.Action, request);
    var publishResult = await publisher.PublishAsync("movie-events", envelope, cancellationToken);

    return Results.Created(
        $"/api/events/movie/{envelope.Id}",
        new EventPublishResponse("success", publishResult.Partition.Value, publishResult.Offset.Value, envelope));
});

app.MapPost("/api/events/user", async (
    UserEventRequest request,
    KafkaEventPublisher publisher,
    CancellationToken cancellationToken) =>
{
    var envelope = EventEnvelope.Create("user", request.Action, request, request.Timestamp);
    var publishResult = await publisher.PublishAsync("user-events", envelope, cancellationToken);

    return Results.Created(
        $"/api/events/user/{envelope.Id}",
        new EventPublishResponse("success", publishResult.Partition.Value, publishResult.Offset.Value, envelope));
});

app.MapPost("/api/events/payment", async (
    PaymentEventRequest request,
    KafkaEventPublisher publisher,
    CancellationToken cancellationToken) =>
{
    var envelope = EventEnvelope.Create("payment", request.Status, request, request.Timestamp);
    var publishResult = await publisher.PublishAsync("payment-events", envelope, cancellationToken);

    return Results.Created(
        $"/api/events/payment/{envelope.Id}",
        new EventPublishResponse("success", publishResult.Partition.Value, publishResult.Offset.Value, envelope));
});

app.Run();

internal sealed class KafkaEventPublisher : IDisposable
{
    private readonly IProducer<string, string> _producer;

    public KafkaEventPublisher(IOptions<KafkaOptions> options)
    {
        var producerConfig = new ProducerConfig
        {
            BootstrapServers = options.Value.BootstrapServers,
            AllowAutoCreateTopics = true
        };

        _producer = new ProducerBuilder<string, string>(producerConfig).Build();
    }

    public Task<DeliveryResult<string, string>> PublishAsync(
        string topic,
        EventEnvelope envelope,
        CancellationToken cancellationToken)
    {
        var message = new Message<string, string>
        {
            Key = envelope.Id,
            Value = JsonSerializer.Serialize(envelope)
        };

        return _producer.ProduceAsync(topic, message, cancellationToken);
    }

    public void Dispose()
    {
        _producer.Flush(TimeSpan.FromSeconds(5));
        _producer.Dispose();
    }
}

internal sealed class KafkaEventConsumer : BackgroundService
{
    private readonly KafkaOptions _options;
    private readonly ILogger<KafkaEventConsumer> _logger;

    public KafkaEventConsumer(IOptions<KafkaOptions> options, ILogger<KafkaEventConsumer> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var consumer = BuildConsumer();
                consumer.Subscribe(_options.Topics);

                while (!stoppingToken.IsCancellationRequested)
                {
                    var result = consumer.Consume(stoppingToken);
                    _logger.LogInformation(
                        "Consumed event from topic {Topic} partition {Partition} offset {Offset}: {Value}",
                        result.Topic,
                        result.Partition.Value,
                        result.Offset.Value,
                        result.Message.Value);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ConsumeException ex)
            {
                _logger.LogWarning(ex, "Kafka consume error. Retrying shortly.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected Kafka consumer failure. Retrying shortly.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private IConsumer<string, string> BuildConsumer()
    {
        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _options.BootstrapServers,
            GroupId = _options.GroupId,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = true,
            AllowAutoCreateTopics = true
        };

        return new ConsumerBuilder<string, string>(consumerConfig).Build();
    }
}

internal sealed class KafkaOptions
{
    [ConfigurationKeyName("KAFKA_BROKERS")]
    public string BootstrapServers { get; init; } = "localhost:9092";

    [ConfigurationKeyName("KAFKA_GROUP_ID")]
    public string GroupId { get; init; } = "cinemaabyss-events-service";

    public string[] Topics { get; init; } = ["movie-events", "user-events", "payment-events"];
}

internal sealed record MovieEventRequest(
    [property: JsonPropertyName("movie_id")] int MovieId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("user_id")] int? UserId,
    [property: JsonPropertyName("rating")] decimal? Rating,
    [property: JsonPropertyName("genres")] string[]? Genres,
    [property: JsonPropertyName("description")] string? Description);

internal sealed record UserEventRequest(
    [property: JsonPropertyName("user_id")] int UserId,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("action")] string Action,
    [property: JsonPropertyName("timestamp")] DateTimeOffset Timestamp);

internal sealed record PaymentEventRequest(
    [property: JsonPropertyName("payment_id")] int PaymentId,
    [property: JsonPropertyName("user_id")] int UserId,
    [property: JsonPropertyName("amount")] decimal Amount,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("timestamp")] DateTimeOffset Timestamp,
    [property: JsonPropertyName("method_type")] string? MethodType);

internal sealed record EventPublishResponse(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("partition")] int Partition,
    [property: JsonPropertyName("offset")] long Offset,
    [property: JsonPropertyName("event")] EventEnvelope Event);

internal sealed record EventEnvelope(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("timestamp")] DateTimeOffset Timestamp,
    [property: JsonPropertyName("payload")] JsonElement Payload)
{
    public static EventEnvelope Create(string type, string action, object payload, DateTimeOffset? timestamp = null)
    {
        var eventTimestamp = timestamp ?? DateTimeOffset.UtcNow;
        var payloadElement = JsonSerializer.SerializeToElement(payload);
        var entityId = ResolveEntityId(type, payloadElement);

        return new EventEnvelope(
            $"{type}-{entityId}-{action}-{eventTimestamp.ToUnixTimeSeconds()}",
            type,
            eventTimestamp,
            payloadElement);
    }

    private static string ResolveEntityId(string type, JsonElement payloadElement)
    {
        var propertyName = type switch
        {
            "movie" => "movie_id",
            "user" => "user_id",
            "payment" => "payment_id",
            _ => "id"
        };

        return payloadElement.TryGetProperty(propertyName, out var idElement)
            ? idElement.ToString()
            : "unknown";
    }
}
