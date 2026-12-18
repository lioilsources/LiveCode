// Task 05 — Idempotency-Key jako endpoint filtr. Vzorové řešení.

using Microsoft.AspNetCore.Http.HttpResults;

// Endpoint filtr ≈ Nest interceptor: obalí handler PŘED i PO a má v ruce jeho výsledek.
// Middleware by tělo četl syrové ze streamu a odpověď chytal po bajtech; filtr má
// zvalidovaný PaymentRequest i výsledný IResult.
public sealed class IdempotencyFilter(IdempotencyStore store) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var key = http.Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(key))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Idempotency-Key header is required");
        }

        var body = context.Arguments.OfType<PaymentRequest>().Single();
        var fingerprint = IdempotencyStore.Fingerprint(body);

        // TryAdd = atomické „zamkni klíč, pokud ho nikdo nemá" (≈ Redis SET NX, SQL INSERT … ON CONFLICT DO NOTHING).
        // 🧨 ContainsKey + indexer je check-then-act: dva souběžné requesty projdou oba a zaplatí dvakrát.
        if (!store.Entries.TryAdd(key, new InProgress(fingerprint)))
        {
            // Pořadí kontrol: jiné tělo → 422 (i když první ještě běží), běží → 409, hotovo → replay.
            if (!store.Entries.TryGetValue(key, out var existing))
            {
                // Klíč mezitím zmizel (první request selhal) — ať to klient zkusí znovu.
                return Conflict();
            }

            if (existing.Fingerprint != fingerprint)
            {
                return TypedResults.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Idempotency-Key was used with a different body");
            }

            if (existing is not Completed done)
            {
                return Conflict(); // 409 hned, nečeká se (jako Stripe)
            }

            http.Response.Headers["Idempotent-Replayed"] = "true";
            return TypedResults.Json(done.Body, statusCode: done.StatusCode);
        }

        try
        {
            var result = await next(context);

            // Results<A, B> by výsledek balil — rozbal ho.
            var inner = result is INestedHttpResult nested ? nested.Result : result;
            if (inner is IStatusCodeHttpResult { StatusCode: >= 200 and < 300 } success)
            {
                var value = inner is IValueHttpResult withValue ? withValue.Value : null;
                store.Entries[key] = new Completed(fingerprint, success.StatusCode.Value, value);
            }
            else
            {
                store.Entries.TryRemove(key, out _); // neúspěch se necachuje
            }

            return result;
        }
        catch
        {
            // Jakákoli výjimka — odmítnutá platba, spadlá brána, i OperationCanceledException
            // po zrušení requestu — klíč uvolní. Jinak by zůstal navěky „in progress".
            store.Entries.TryRemove(key, out _);
            throw;
        }
    }

    static ProblemHttpResult Conflict() =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "A request with this Idempotency-Key is in progress");
}
