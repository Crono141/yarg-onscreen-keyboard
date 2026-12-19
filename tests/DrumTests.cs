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
    }
}
