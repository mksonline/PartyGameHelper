using PartyGameHelper.Core;

namespace PartyGameHelper.Tests;

public class CartoonTests
{
    [Fact]
    public void Every_moment_has_a_reaction_and_no_word_comes_twice_in_a_row()
    {
        var cast = new CartoonCast();
        foreach (var kind in Enum.GetValues<MomentKind>().Where(k => k != MomentKind.Tick))
        {
            var last = "";
            for (var i = 0; i < 40; i++)
            {
                var reaction = cast.React(new(kind));
                Assert.NotEqual("", reaction.Words);
                Assert.NotEqual(last, reaction.Words);
                last = reaction.Words;
            }
        }
    }

    [Fact]
    public void A_tick_is_only_a_sound()
    {
        var reaction = new CartoonCast().React(new(MomentKind.Tick));
        Assert.Equal("", reaction.Words);
        Assert.NotEqual("", reaction.Sound);
    }

    [Fact]
    public void A_character_keeps_its_own_voice()
    {
        var cast = new CartoonCast();
        Assert.Equal(CartoonCast.Characters.Count, CartoonCast.Characters.Select(c => (c.Pitch, c.Rate)).Distinct().Count());
        for (var i = 0; i < CartoonCast.Characters.Count; i++)
            Assert.Equal(CartoonCast.Characters[i].Pitch, cast.React(new(MomentKind.Good, i)).Pitch);
    }

    [Fact]
    public void Every_sound_exists_in_the_script()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "PartyGameHelper.slnx")))
            folder = folder.Parent!;
        var script = File.ReadAllText(Path.Combine(folder.FullName, "src/PartyGameHelper.UI/wwwroot/voice.js"));
        foreach (var kind in Enum.GetValues<MomentKind>())
            Assert.Contains($"'{new CartoonCast().React(new(kind)).Sound}': function", script);
    }
}
