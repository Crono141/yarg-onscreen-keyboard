using System.Linq;
using Xunit;
using YargOnscreenKeyboard.Model;
using static YargOnscreenKeyboard.Model.KeyInput;

namespace YargOnscreenKeyboard.Tests
{
    /// <summary>The hint line follows whoever opened the keyboard (Crono141, 2026-12-20).</summary>
    public class HintTests
    {
        private static string LabelFor(KeyboardView view, HintKind kind, KeyInput button) =>
            Hints.For(view, kind).Single(h => h.Buttons.Contains(button)).Label;

        [Fact]
        public void Drums_grid_shows_yellow_up_blue_down_kick_columns_green_select()
        {
            Assert.Equal("Up", LabelFor(KeyboardView.Grid, HintKind.Drums, Yellow));
            Assert.Equal("Down", LabelFor(KeyboardView.Grid, HintKind.Drums, Blue));
            Assert.Equal("Next Column", LabelFor(KeyboardView.Grid, HintKind.Drums, Orange));
            Assert.Equal("Select", LabelFor(KeyboardView.Grid, HintKind.Drums, Green));
            Assert.Equal("Back", LabelFor(KeyboardView.Grid, HintKind.Drums, Red));
        }

        [Fact]
        public void Gamepad_shows_only_the_dpad_green_and_red()
        {
            foreach (var view in new[] { KeyboardView.Root, KeyboardView.Grid, KeyboardView.Group })
            {
                var buttons = Hints.For(view, HintKind.Gamepad).SelectMany(h => h.Buttons).ToArray();
                Assert.Equal(new[] { Up, Left, Green, Red }, buttons);
            }
        }

        [Fact]
        public void Guitar_shows_the_three_frets_together()
        {
            foreach (var view in new[] { KeyboardView.Root, KeyboardView.Grid, KeyboardView.Group })
                Assert.Contains(Hints.For(view, HintKind.Guitar), h => h.Buttons.SequenceEqual(new[] { Yellow, Blue, Orange }));
        }

        [Fact]
        public void Every_view_and_kind_has_a_way_back()
        {
            foreach (HintKind kind in System.Enum.GetValues(typeof(HintKind)))
                foreach (KeyboardView view in System.Enum.GetValues(typeof(KeyboardView)))
                    Assert.Contains(Hints.For(view, kind), h => h.Buttons.Contains(Red));
        }
    }
}
