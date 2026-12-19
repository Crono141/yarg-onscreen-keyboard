using Xunit;
using YargOnscreenKeyboard.Model;
using static YargOnscreenKeyboard.Model.KeyInput;

namespace YargOnscreenKeyboard.Tests
{
    /// <summary>
    /// Drums: yellow/blue pads step rows (Up/Down), the kick cycles the column (CycleColumn), Green opens/types, Red
    /// goes back. Gamepads and d-pads: the held direction points at a cell and snaps back to the center on release.
    /// </summary>
    public class DrumAndPointerTests
    {
        private static KeyboardResult Press(KeyboardModel model, params KeyInput[] inputs)
        {
            var result = KeyboardResult.None;
            foreach (var input in inputs) result = model.Apply(input);
            return result;
        }

        [Fact]
        public void Kick_cycles_the_column_left_to_right_and_wraps()
        {
            var model = new KeyboardModel();
            Press(model, Up, Green);
            Assert.Equal(1, model.Column);
            Assert.Equal(KeyboardResult.Changed, model.Apply(CycleColumn));
            Assert.Equal(2, model.Column);
            model.Apply(CycleColumn);
            Assert.Equal(0, model.Column);
            model.Apply(CycleColumn);
            Assert.Equal(1, model.Column);
        }

        [Fact]
        public void Kick_does_nothing_at_the_root_or_in_a_group()
        {
            var model = new KeyboardModel();
            Assert.Equal(KeyboardResult.None, model.Apply(CycleColumn));
            Press(model, Up, Green, Green);
            Assert.Equal(KeyboardView.Group, model.View);
            Assert.Equal(KeyboardResult.None, model.Apply(CycleColumn));
        }

        [Fact]
        public void Types_a_word_with_only_pads_and_kick()
        {
            // "Go": no cymbals, no colored inputs at all.
            var model = new KeyboardModel(caseMode: CaseMode.Words);
            Press(model, Up, Green);                         // letters
            Press(model, Up, CycleColumn, Green, Up, Green); // GHI, then G
            Press(model, Green, Down, Green);                // MNO, then o
            Assert.Equal(KeyboardResult.Done, Press(model, Red, Green));
            Assert.Equal("Go", model.Text);
        }

        [Fact]
        public void Pointing_selects_the_cell_in_that_direction()
        {
            var model = new KeyboardModel();
            Press(model, Up, Green);
            Assert.Equal(KeyboardResult.Changed, model.Point(-1, -1));
            Assert.Equal(0, model.Row);
            Assert.Equal(0, model.Column);
            Assert.Equal(KeyboardResult.None, model.Point(-1, -1));

            model.Point(1, 1);
            Assert.Equal(2, model.Row);
            Assert.Equal(2, model.Column);

            model.Point(0, 0);
            Assert.Equal(1, model.Row);
            Assert.Equal(1, model.Column);
        }

        [Fact]
        public void Green_opens_the_cell_being_pointed_at()
        {
            var model = new KeyboardModel();
            Press(model, Up, Green);
            model.Point(-1, -1);
            model.Apply(Green);
            Assert.Equal("abc", model.Group);
        }

        [Fact]
        public void Pointing_uses_only_the_vertical_direction_at_the_root_and_in_a_group()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Words);
            model.Point(-1, 1);
            Assert.Equal(RootItem.Letters, KeyboardLayout.Root[model.Row]);

            Press(model, Green, Green); // letters, then MNO
            model.Point(1, -1);
            Assert.Equal(2, model.Row); // 'o'
            model.Apply(Green);
            Assert.Equal("O", model.Text);
        }

        [Fact]
        public void Types_a_word_by_pointing()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Lower);
            model.Point(-1, 0); Press(model, Green);  // letters
            model.Point(0, 0);
            model.Point(1, -1); Press(model, Green);  // STU
            model.Point(1, 0); Press(model, Green);   // u
            model.Point(-1, 1); Press(model, Green);  // GHI
            model.Point(1, 0); Press(model, Green);   // i
            Assert.Equal("ui", model.Text);
        }
    }
}
