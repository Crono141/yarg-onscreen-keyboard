using Xunit;
using YargOnscreenKeyboard.Model;
using static YargOnscreenKeyboard.Model.KeyInput;

namespace YargOnscreenKeyboard.Tests
{
    /// <summary>Drums: yellow/blue pads step rows (Up/Down), the kick cycles the column (CycleColumn), Green opens/types, Red goes back.</summary>
    public class DrumTests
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
            Press(model, Yellow);
            Assert.Equal(1, model.Column);
            Assert.Equal(KeyboardResult.Changed, model.Apply(CycleColumn));
            Assert.Equal(2, model.Column);
            model.Apply(CycleColumn);
            Assert.Equal(0, model.Column);
            model.Apply(CycleColumn);
            Assert.Equal(1, model.Column);
        }

        [Fact]
        public void Kick_moves_along_the_root_and_cycles_the_letters_in_a_group()
        {
            var model = new KeyboardModel();
            Assert.Equal(KeyboardResult.Changed, model.Apply(CycleColumn)); // Clear
            Assert.Equal(1, model.Column);
            Press(model, CycleColumn, CycleColumn);                        // Numbers & Symbols, then back to Letters
            Assert.Equal(RootItem.Letters, model.RootSelection);
            Press(model, Green, Green);        // letters, then MNO with 'n' highlighted
            Assert.Equal(KeyboardView.Group, model.View);
            Assert.Equal(KeyboardResult.Changed, model.Apply(CycleColumn));
            Assert.Equal(2, model.Column);        // 'o'
            model.Apply(CycleColumn);
            Assert.Equal(0, model.Column);        // 'm'
        }

        [Fact]
        public void Types_a_word_with_only_pads_and_kick()
        {
            // "Go": no cymbals, no colored inputs at all.
            var model = new KeyboardModel(caseMode: CaseMode.Words);
            Press(model, Yellow);                         // letters
            Press(model, Up, CycleColumn, Green);            // GHI ('h' highlighted)
            Press(model, CycleColumn, CycleColumn, Green);   // i, then g: G
            Press(model, Green, CycleColumn, Green);         // MNO, then o
            Assert.Equal(KeyboardResult.Done, Press(model, Red, Red));
            Assert.Equal("Go", model.Text);
        }

        [Fact]
        public void Types_a_capitalized_word_with_shift_exactly_as_the_design_doc_describes()
        {
            var model = new KeyboardModel();
            Press(model, Yellow);                         // letters
            Press(model, Up, CycleColumn, Green);            // opens ghi, h highlighted
            Press(model, Down, CycleColumn, Green);          // bottom row on delete, kick to shift, shift on
            Assert.True(model.ShiftArmed);
            Press(model, Up, CycleColumn, Green);            // back on the letters at i, kick to g: G
            Press(model, Green, CycleColumn, Green);         // opens mno, kick to o: o
            Assert.Equal(KeyboardResult.Done, Press(model, Red, Red));
            Assert.Equal("Go", model.Text);
        }
    }
}
