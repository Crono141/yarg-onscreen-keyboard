using System;
using System.Linq;
using Xunit;
using YargOnscreenKeyboard.Model;
using static YargOnscreenKeyboard.Model.KeyInput;

namespace YargOnscreenKeyboard.Tests
{
    /// <summary>The hint line follows whoever opened the keyboard (Crono141, 2026-12-20).</summary>
    public class HintTests
    {
        private static readonly KeyboardView[] Views = { KeyboardView.Root, KeyboardView.Grid, KeyboardView.Group };

        private static string LabelFor(KeyboardView view, HintKind kind, KeyInput button, bool onBottomRow = false) =>
            Hints.For(view, kind, onBottomRow).Single(h => h.Buttons.Contains(button)).Label;

        private static KeyInput[] ColoredOrder(KeyboardView view, HintKind kind, bool onBottomRow = false) =>
            Hints.For(view, kind, onBottomRow).SelectMany(h => h.Buttons)
                .Where(b => b is Green or Red or Yellow or Blue or Orange).ToArray();

        [Fact]
        public void Drums_show_yellow_up_blue_down_kick_columns_green_select()
        {
            Assert.Equal("Up", LabelFor(KeyboardView.Grid, HintKind.Drums, Yellow));
            Assert.Equal("Down", LabelFor(KeyboardView.Grid, HintKind.Drums, Blue));
            Assert.Equal("Next Column", LabelFor(KeyboardView.Grid, HintKind.Drums, Orange));
            Assert.Equal("Select", LabelFor(KeyboardView.Grid, HintKind.Drums, Green));
            Assert.Equal("Type", LabelFor(KeyboardView.Group, HintKind.Drums, Green));
            Assert.Equal("Back", LabelFor(KeyboardView.Grid, HintKind.Drums, Red));
        }

        [Fact]
        public void Drum_hints_follow_the_pads_with_the_kick_last()
        {
            foreach (var view in Views)
                Assert.Equal(new[] { Red, Yellow, Blue, Green, Orange }, ColoredOrder(view, HintKind.Drums));
        }

        [Fact]
        public void Guitar_hints_follow_the_frets_with_red_first()
        {
            foreach (var view in Views)
            {
                Assert.Equal(new[] { Red, Yellow, Blue, Orange }, ColoredOrder(view, HintKind.Guitar));
                Assert.Equal(new[] { Red, Yellow, Blue, Orange }, ColoredOrder(view, HintKind.Guitar, onBottomRow: true));
            }
        }

        [Fact]
        public void Guitar_labels_name_what_each_fret_does_here()
        {
            Assert.Equal("Letters", LabelFor(KeyboardView.Root, HintKind.Guitar, Yellow));
            Assert.Equal("Clear", LabelFor(KeyboardView.Root, HintKind.Guitar, Blue));
            Assert.Equal("Symbols", LabelFor(KeyboardView.Root, HintKind.Guitar, Orange));
            Assert.Equal("Close", LabelFor(KeyboardView.Root, HintKind.Guitar, Red));

            foreach (var view in Views)
            {
                Assert.Equal("Space", LabelFor(view, HintKind.Guitar, Yellow, onBottomRow: true));
                Assert.Equal("Delete", LabelFor(view, HintKind.Guitar, Blue, onBottomRow: true));
                Assert.Equal("Shift", LabelFor(view, HintKind.Guitar, Orange, onBottomRow: true));
            }

            var type = Hints.For(KeyboardView.Group, HintKind.Guitar).Single(h => h.Buttons.Contains(Yellow));
            Assert.Equal(("Type", "Capital"), (type.Label, type.Hold));
        }

        [Fact]
        public void Gamepad_shows_green_red_and_the_dpad()
        {
            foreach (var view in Views)
            {
                var buttons = Hints.For(view, HintKind.Gamepad).SelectMany(h => h.Buttons).ToArray();
                Assert.Equal(new[] { Green, Red, Up, Left }, buttons);
            }
        }

        [Fact]
        public void Every_view_and_kind_has_a_way_back()
        {
            foreach (HintKind kind in Enum.GetValues(typeof(HintKind)))
                foreach (var view in Views)
                    foreach (bool bottom in new[] { false, true })
                        Assert.Contains(Hints.For(view, kind, bottom), h => h.Buttons.Contains(Red));
        }

        [Fact]
        public void Drum_cymbals_step_rows_like_the_pads_and_the_kick_steps_columns()
        {
            Assert.Equal(Up, Hints.ForDrums(Yellow));
            Assert.Equal(Down, Hints.ForDrums(Blue));
            Assert.Equal(CycleColumn, Hints.ForDrums(Orange));
            Assert.Equal(Green, Hints.ForDrums(Green));
            Assert.Equal(Red, Hints.ForDrums(Red));
        }

        [Fact]
        public void A_drummer_types_with_pads_kick_and_green()
        {
            var model = new KeyboardModel();
            // Green: letters. Yellow: up to "abc def ghi". Kick: from def to ghi. Green: open it, on its middle
            // letter (h). Kick twice: h, i, then wrapping to g. Green: type it.
            foreach (var input in new[] { Green, Yellow, Orange, Green, Orange, Orange, Green })
                model.Apply(Hints.ForDrums(input));
            Assert.Equal("g", model.Text);
        }
    }
}
