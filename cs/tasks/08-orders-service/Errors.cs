// Task 08 — doménové chyby. Připravené, neměň.

/// <summary>Předek všech doménových chyb. Code jde ven v JSONu ("out_of_stock").</summary>
public abstract class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class OrderNotFoundException(Guid orderId)
    : DomainException("order_not_found", $"order {orderId} not found");

public sealed class OutOfStockException(string sku, int requested, int available)
    : DomainException("out_of_stock", $"not enough '{sku}': requested {requested}, available {available}");

public sealed class UnknownSkuException(string sku)
    : DomainException("unknown_sku", $"unknown sku '{sku}'");

public sealed class InvalidOrderException(string message)
    : DomainException("invalid_order", message);
