// Task 08 — vstupní DTO pro POST /orders. Zadání: README.md.

/// <summary>TODO: { "items": [ { "sku": "A", "qty": 3 } ] } — items povinné a neprázdné.</summary>
public sealed record PlaceOrderRequest;

/// <summary>TODO: sku povinné, qty celé číslo ≥ 1.</summary>
public sealed record OrderLineRequest;
