// Výjimky: vlastní hierarchie, InnerException (= Go %w), filtry `when`, `throw;` vs `throw ex;`,
// pořadí catch / finally; `using` a `await using` jako `defer`; malý Result<T>.
//   dotnet run lessons/G2-types-generics-errors/examples/03-exceptions-and-using.cs

// 1) Vlastní chyba s poli + zabalení příčiny ------------------------------------------
Console.WriteLine("1) InnerException = %w");
var repo = new OrderRepo();
try
{
    repo.LoadTotal("o42");
}
catch (NotFoundException e)                       // ≈ errors.As(err, &nf)
{
    Console.WriteLine($"   {e.GetType().Name}: {e.Message} (Entity={e.Entity}, Id={e.Id})");
    for (Exception? inner = e.InnerException; inner is not null; inner = inner.InnerException)
        Console.WriteLine($"   ↳ příčina: {inner.GetType().Name}: {inner.Message}");     // ≈ errors.Unwrap
}

// 🧨 catch se dívá jen na VRCHNÍ typ, ne na řetěz InnerException (Go errors.As prochází celý)
try
{
    try { repo.LoadTotal("o42"); }
    catch (NotFoundException e) { throw new StorageException("cannot build invoice", e); }
}
catch (NotFoundException) { Console.WriteLine("   sem se nedostaneš"); }
catch (AppException e) { Console.WriteLine($"   🧨 catch (NotFoundException) nezabral, chytil AppException: {e.Message}"); }

// 2) Filtry `when`: rozhodnutí bez rozbalení zásobníku ------------------------------
Console.WriteLine("2) exception filters");
foreach (var status in new[] { 404, 503, 400 })
{
    try
    {
        CallApi(status);
    }
    catch (ApiException e) when (e.Status == 404) { Console.WriteLine($"   {status}: not found → vracím null"); }
    catch (ApiException e) when (e.Status >= 500) { Console.WriteLine($"   {status}: server error → retry"); }
    catch (ApiException e) { Console.WriteLine($"   {status}: ostatní → {e.Message}"); }
}

// filtr běží PŘED finally vnitřních rámců → loguj se zachovaným stavem a nechytej
try
{
    try { Inner(); }
    catch (Exception e) when (LogAndContinue(e)) { Console.WriteLine("   nikdy"); }
}
catch (InvalidOperationException) { Console.WriteLine("   venku chycená původní výjimka"); }

// 3) throw; vs throw ex; ------------------------------------------------------------
Console.WriteLine("3) throw; vs throw ex;");
try { Rethrow(); }
catch (Exception e) { Console.WriteLine($"   throw;    vrchní rámec: {TopFrame(e)}"); }
try { RethrowEx(); }
catch (Exception e) { Console.WriteLine($"   throw ex; vrchní rámec: {TopFrame(e)}  ← 🧨 původní místo je pryč"); }

// 4) finally: vždy, i po return -------------------------------------------------------
Console.WriteLine("4) finally");
Console.WriteLine($"   Parse(\"42\") = {Parse("42")}");
Console.WriteLine($"   Parse(\"x\") = {Parse("x")}");

// 5) using = defer: úklid v opačném pořadí, i po výjimce ----------------------------
Console.WriteLine("5) using / await using");
try
{
    using var db = new Resource("db");           // using declaration: Dispose na konci bloku
    using var file = new Resource("file");
    Console.WriteLine("   pracuju");
    throw new InvalidOperationException("disk full");
}
catch (InvalidOperationException e) { Console.WriteLine($"   chyceno až po úklidu: {e.Message}"); }

await using (var conn = new AsyncConnection("pg"))  // using block: Dispose na konci závorky
{
    Console.WriteLine("   query");
}

// 6) Result<T>: chyba jako hodnota (Go styl) ------------------------------------------
Console.WriteLine("6) Result<T>");
foreach (var raw in new[] { "8080", "abc", "70000" })
{
    var message = ParsePort(raw) switch
    {
        { IsOk: true, Value: var port } => $"ok {port}",
        { Error: var error } => $"error: {error}",
    };
    Console.WriteLine($"   ParsePort(\"{raw}\") → {message}");
}

// --- pomocné funkce ---------------------------------------------------------------------
static void CallApi(int status) => throw new ApiException(status, $"HTTP {status}");

static void Inner()
{
    try { throw new InvalidOperationException("boom"); }
    finally { Console.WriteLine("   finally ve vnitřní metodě"); }
}

static bool LogAndContinue(Exception e)
{
    Console.WriteLine($"   filtr: loguju {e.GetType().Name} (zásobník ještě nerozbalený)");
    return false;                                 // false = nechytám, výjimka letí dál
}

static void Fail() => throw new InvalidOperationException("boom");

static void Rethrow()
{
    try { Fail(); }
    catch (InvalidOperationException) { throw; }
}

static void RethrowEx()
{
    try { Fail(); }
#pragma warning disable CA2200 // lekce: `throw ex;` přepíše stack trace (CA2200: Re-throwing caught exception changes stack information)
    catch (InvalidOperationException ex) { throw ex; }
#pragma warning restore CA2200
}

static string TopFrame(Exception e) =>
    e.StackTrace!.Split('\n')[0].Trim().Split(" in ")[0].Replace("Program.<<Main>$>g__", "").Split('|')[0];

static int Parse(string s)
{
    try
    {
        return int.Parse(s);
    }
    catch (FormatException)
    {
        Console.WriteLine("   catch FormatException");
        return -1;
    }
    finally
    {
        Console.WriteLine($"   finally pro \"{s}\" (běží až po vyhodnocení return)");
        // return 0;                              ❌ CS0157: Control cannot leave the body of a finally clause
    }
}

static Result<int> ParsePort(string raw)
{
    if (!int.TryParse(raw, out var port)) return Result<int>.Fail("not an integer");
    if (port is < 1 or > 65535) return Result<int>.Fail("out of range");
    return Result<int>.Ok(port);
}

// --- typy ------------------------------------------------------------------------------
class AppException(string message, Exception? inner = null) : Exception(message, inner);

sealed class NotFoundException(string entity, string id, Exception? inner = null)
    : AppException($"{entity} {id} not found", inner)
{
    public string Entity { get; } = entity;
    public string Id { get; } = id;
}

sealed class StorageException(string message, Exception inner) : AppException(message, inner);

sealed class ApiException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

sealed class OrderRepo
{
    private readonly Dictionary<string, int> _totals = new() { ["o1"] = 100 };

    public int LoadTotal(string id)
    {
        try
        {
            return _totals[id];                       // indexer na chybějící klíč hází
        }
        catch (KeyNotFoundException e)
        {
            throw new NotFoundException("order", id, e);  // ≈ fmt.Errorf("order %s: %w", id, err)
        }
    }
}

sealed class Resource : IDisposable
{
    private readonly string _name;
    public Resource(string name) { _name = name; Console.WriteLine($"   open {name}"); }
    public void Dispose() => Console.WriteLine($"   close {_name}");
}

sealed class AsyncConnection : IAsyncDisposable
{
    private readonly string _name;
    public AsyncConnection(string name) { _name = name; Console.WriteLine($"   connect {name}"); }

    public async ValueTask DisposeAsync()
    {
        await Task.Yield();                           // async úklid: flush, close socketu
        Console.WriteLine($"   disconnect {_name} (DisposeAsync)");
    }
}

readonly record struct Result<T>(bool IsOk, T? Value, string? Error)
{
    public static Result<T> Ok(T value) => new(true, value, null);
    public static Result<T> Fail(string error) => new(false, default, error);
}

// Výstup:
// 1) InnerException = %w
//    NotFoundException: order o42 not found (Entity=order, Id=o42)
//    ↳ příčina: KeyNotFoundException: The given key 'o42' was not present in the dictionary.
//    🧨 catch (NotFoundException) nezabral, chytil AppException: cannot build invoice
// 2) exception filters
//    404: not found → vracím null
//    503: server error → retry
//    400: ostatní → HTTP 400
//    filtr: loguju InvalidOperationException (zásobník ještě nerozbalený)
//    finally ve vnitřní metodě
//    venku chycená původní výjimka
// 3) throw; vs throw ex;
//    throw;    vrchní rámec: at Fail
//    throw ex; vrchní rámec: at RethrowEx  ← 🧨 původní místo je pryč
// 4) finally
//    finally pro "42" (běží až po vyhodnocení return)
//    Parse("42") = 42
//    catch FormatException
//    finally pro "x" (běží až po vyhodnocení return)
//    Parse("x") = -1
// 5) using / await using
//    open db
//    open file
//    pracuju
//    close file
//    close db
//    chyceno až po úklidu: disk full
//    connect pg
//    query
//    disconnect pg (DisposeAsync)
// 6) Result<T>
//    ParsePort("8080") → ok 8080
//    ParsePort("abc") → error: not an integer
//    ParsePort("70000") → error: out of range
