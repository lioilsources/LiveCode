using System.Diagnostics;
using System.Net;
using System.Text;

public class IdempotencyKeyTests : IAsyncLifetime
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);
    const string Body = """{"customer":"acme","amountCents":1999,"currency":"EUR"}""";

    /// <summary>Fake brána: počítá platby, umí podržet platbu otevřenou (Gate) nebo selhat (Fail).</summary>
    sealed class FakeGateway : IPaymentGateway
    {
        int _charges;
        public int Charges => Volatile.Read(ref _charges);
        public TaskCompletionSource? Gate { get; set; }
        public Func<Exception>? Fail { get; set; }
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<Payment> ChargeAsync(PaymentRequest request, CancellationToken ct)
        {
            Interlocked.Increment(ref _charges);
            try
            {
                if (Gate is { } gate)
                {
                    await gate.Task.WaitAsync(ct);
                }
            }
            catch (OperationCanceledException)
            {
                Cancelled.TrySetResult();
                throw;
            }

            if (Fail?.Invoke() is { } error)
            {
                throw error;
            }

            return new Payment(Guid.NewGuid(), request.Customer, request.AmountCents, request.Currency, "captured");
        }
    }

    readonly FakeGateway _gateway = new();
    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = await StartApp(_gateway);
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<WebApplication> StartApp(IPaymentGateway gateway)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
            b.Services.AddSingleton(gateway);
        });
        await app.StartAsync();
        return app;
    }

    static Task<HttpResponseMessage> Pay(HttpClient client, string? key, string body = Body, CancellationToken ct = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/payments")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        return client.SendAsync(request, ct);
    }

    Task<HttpResponseMessage> Pay(string? key, string body = Body, CancellationToken ct = default) => Pay(_client, key, body, ct);

    static bool Replayed(HttpResponseMessage res) =>
        res.Headers.TryGetValues("Idempotent-Replayed", out var values) && values.Single() == "true";

    async Task WaitUntil(Func<bool> condition)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.Elapsed > Guard)
            {
                throw new TimeoutException("podmínka nenastala do 2 s");
            }

            await Task.Delay(1);
        }
    }

    // --- sekvenčně -------------------------------------------------------------------

    [Fact]
    public async Task FirstRequest_Charges_AndReturns201()
    {
        var res = await Pay("k1");

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Contains("\"customer\":\"acme\"", await res.Content.ReadAsStringAsync());
        Assert.False(Replayed(res));
        Assert.Equal(1, _gateway.Charges);
    }

    [Fact]
    public async Task RepeatWithSameKeyAndBody_ReplaysTheStoredResponse()
    {
        var first = await Pay("k1");
        var second = await Pay("k1");

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync()); // stejné id
        Assert.True(Replayed(second));
        Assert.Equal(1, _gateway.Charges); // podruhé se neplatí
    }

    [Fact]
    public async Task KeyOrderInTheJsonBody_DoesNotMatter()
    {
        await Pay("k1");

        var res = await Pay("k1", """{ "currency": "EUR", "amountCents": 1999, "customer": "acme" }""");

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.True(Replayed(res));
        Assert.Equal(1, _gateway.Charges);
    }

    [Fact]
    public async Task DifferentKeys_AreIndependentPayments()
    {
        var a = await Pay("k1");
        var b = await Pay("k2");

        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
        Assert.NotEqual(await a.Content.ReadAsStringAsync(), await b.Content.ReadAsStringAsync());
        Assert.Equal(2, _gateway.Charges);
    }

    [Fact]
    public async Task SameKeyWithADifferentBody_Is422()
    {
        await Pay("k1");

        var res = await Pay("k1", """{"customer":"acme","amountCents":5000,"currency":"EUR"}""");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal(1, _gateway.Charges);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task MissingOrBlankKey_Is400_AndNothingIsCharged(string? key)
    {
        var res = await Pay(key);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, _gateway.Charges);
    }

    [Fact]
    public async Task DeclinedPayment_IsNotCached_SoARetryChargesAgain()
    {
        _gateway.Fail = () => new PaymentDeclinedException("insufficient funds");
        Assert.Equal(HttpStatusCode.PaymentRequired, (await Pay("k1")).StatusCode);

        _gateway.Fail = null;
        var retry = await Pay("k1");

        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.False(Replayed(retry));
        Assert.Equal(2, _gateway.Charges);
    }

    [Fact]
    public async Task AfterADeclinedPayment_TheKeyAcceptsACorrectedBody()
    {
        _gateway.Fail = () => new PaymentDeclinedException("limit exceeded");
        await Pay("k1", """{"customer":"acme","amountCents":99999,"currency":"EUR"}""");

        _gateway.Fail = null;
        var res = await Pay("k1");

        Assert.Equal(HttpStatusCode.Created, res.StatusCode); // ne 422: neúspěch klíč nespálil
    }

    [Fact]
    public async Task GatewayCrash_Is500_AndReleasesTheKey()
    {
        _gateway.Fail = () => new InvalidOperationException("connection reset");
        Assert.Equal(HttpStatusCode.InternalServerError, (await Pay("k1")).StatusCode);

        _gateway.Fail = null;

        Assert.Equal(HttpStatusCode.Created, (await Pay("k1")).StatusCode);
    }

    [Fact]
    public async Task InvalidBody_NeverReachesTheGateway_AndDoesNotBurnTheKey()
    {
        var invalid = await Pay("k1", """{"customer":"acme","amountCents":0,"currency":"EUR"}""");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var valid = await Pay("k1");

        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
        Assert.False(Replayed(valid));
        Assert.Equal(1, _gateway.Charges);
    }

    [Fact]
    public async Task StateLivesInTheAppInstance()
    {
        await Pay("k1");

        var otherGateway = new FakeGateway();
        await using var other = await StartApp(otherGateway);
        var res = await Pay(other.GetTestClient(), "k1");

        Assert.False(Replayed(res));
        Assert.Equal(1, otherGateway.Charges);
    }

    // --- souběžně ---------------------------------------------------------------------

    [Fact]
    public async Task DuplicateWhileTheFirstIsInFlight_Gets409Immediately()
    {
        _gateway.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = Pay("k1");
        await WaitUntil(() => _gateway.Charges == 1);

        var duplicate = await Pay("k1").WaitAsync(Guard); // nečeká na první

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        _gateway.Gate.SetResult();
        Assert.Equal(HttpStatusCode.Created, (await first.WaitAsync(Guard)).StatusCode);
        Assert.True(Replayed(await Pay("k1"))); // po doběhnutí už replay
        Assert.Equal(1, _gateway.Charges);
    }

    [Fact]
    public async Task OtherKeys_AreNotBlockedByARequestInFlight()
    {
        _gateway.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = Pay("k1");
        await WaitUntil(() => _gateway.Charges == 1);

        _gateway.Gate = null; // další platby projdou hned
        var other = await Pay("k2").WaitAsync(Guard);

        Assert.Equal(HttpStatusCode.Created, other.StatusCode);
        Assert.False(first.IsCompleted);
    }

    [Fact]
    public async Task ParallelDuplicates_ChargeExactlyOnce()
    {
        // ContainsKey + indexer (check-then-act) pustí mezi kontrolou a zápisem další vlákno.
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _gateway.Gate = gate;

        var requests = Enumerable.Range(0, 20).Select(_ => Task.Run(() => Pay("k1"))).ToArray();
        await WaitUntil(() => _gateway.Charges >= 1);
        await Task.Delay(30);
        gate.SetResult();
        var responses = await Task.WhenAll(requests).WaitAsync(Guard);

        Assert.Equal(1, _gateway.Charges);
        Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
    }

    [Fact]
    public async Task CancelledRequest_ReleasesTheKey()
    {
        // Klient to vzdá uprostřed platby → RequestAborted → brána dostane OperationCanceledException.
        // 🧨 Úklid jen v `catch (PaymentDeclinedException)` by klíč nechal navěky „in progress".
        _gateway.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource();
        var first = Pay("k1", ct: cts.Token);
        await WaitUntil(() => _gateway.Charges == 1);

        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        await _gateway.Cancelled.Task.WaitAsync(Guard);

        _gateway.Gate = null;
        HttpResponseMessage retry;
        var sw = Stopwatch.StartNew();
        do
        {
            retry = await Pay("k1"); // úklid na serveru může doběhnout o chvilku později
        }
        while (retry.StatusCode == HttpStatusCode.Conflict && sw.Elapsed < Guard);

        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }
}
