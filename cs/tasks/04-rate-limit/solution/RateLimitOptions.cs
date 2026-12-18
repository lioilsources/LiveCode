// Task 04 — nastavení limiteru. Připravené, neměň.

public sealed class RateLimitOptions
{
    /// <summary>Kolik requestů smí jeden klient za jedno okno.</summary>
    public int PermitLimit { get; set; } = 3;

    /// <summary>Délka okna.</summary>
    public TimeSpan Window { get; set; } = TimeSpan.FromSeconds(10);
}
