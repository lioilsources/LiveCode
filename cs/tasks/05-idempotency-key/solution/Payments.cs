// Task 05 — platby: vstup, výstup, port na platební bránu. Připravené, neměň.

using System.ComponentModel.DataAnnotations;

public sealed record PaymentRequest(
    [Required] string Customer,
    [Range(1, 100_000_000)] long AmountCents,
    [Required, StringLength(3, MinimumLength = 3)] string Currency);

public sealed record Payment(Guid Id, string Customer, long AmountCents, string Currency, string Status);

/// <summary>Port na platební bránu (v produkci HTTP klient na Stripe a spol.).</summary>
public interface IPaymentGateway
{
    Task<Payment> ChargeAsync(PaymentRequest request, CancellationToken ct);
}

/// <summary>Brána platbu odmítla. Na 402 ji překládá PaymentDeclinedHandler v App.cs.</summary>
public sealed class PaymentDeclinedException(string reason) : Exception(reason);

/// <summary>Výchozí brána pro ruční spuštění; testy ji nahradí fake.</summary>
public sealed class AlwaysApprovingGateway : IPaymentGateway
{
    public Task<Payment> ChargeAsync(PaymentRequest request, CancellationToken ct) =>
        Task.FromResult(new Payment(Guid.NewGuid(), request.Customer, request.AmountCents, request.Currency, "captured"));
}
