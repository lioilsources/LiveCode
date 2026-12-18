// Task 08 — vstupní DTO pro POST /orders. Vzorové řešení.

using System.ComponentModel.DataAnnotations;

// Public, jinak je validační generátor přeskočí. Vnořené recordy a kolekce validuje sám
// (chyby pod klíči "Items[0].Qty") — v Nestu na to byl @ValidateNested + @Type.
public sealed record PlaceOrderRequest([Required, MinLength(1)] List<OrderLineRequest> Items);

public sealed record OrderLineRequest([Required] string Sku, [Range(1, int.MaxValue)] int Qty);
