using PartyGameHelper.Core;

namespace PartyGameHelper.Games.Tambola;

public sealed class TambolaGame : IGame
{
    public string Id => "tambola";

    public string Name => "Tambola";

    public IReadOnlyList<string> NameMishearings => ["tombola", "tambula", "tumbola", "tombula", "tamboola", "timbola"];

    public string Description => "Picks the numbers from 1 to 90 at random and shows them on the board.";

    public IReadOnlyList<GameCommand> Commands => [TambolaSession.PickNext];

    public Type BoardView => typeof(TambolaBoard);

    public Type Thumbnail => typeof(TambolaPicture);

    public string StyleSheet => "_content/PartyGameHelper.Games.Tambola/tambola.css";

    public IGameSession NewSession() => new TambolaSession();

    public IGameSession? Restore(string state) => TambolaSession.Restore(state);
}
