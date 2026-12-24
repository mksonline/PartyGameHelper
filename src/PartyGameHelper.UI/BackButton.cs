namespace PartyGameHelper.UI;

/// <summary>A device's own back button or gesture. Register one only where the app gets it itself, which a browser page doesn't.</summary>
public sealed class BackButton
{
    /// <summary>Set by the page when it opens. Returns false when there is nothing to go back to, so back should leave the app.</summary>
    public Func<Task<bool>>? Pressed { get; set; }
}
