using Xunit;
using YargOnscreenKeyboard.Model;
using static YargOnscreenKeyboard.Model.KeyInput;

namespace YargOnscreenKeyboard.Tests
{
    /// <summary>
    /// The bottom row, always present: SPACE / DELETE / SHIFT under the Yellow / Blue / Orange columns. Reached by
    /// moving down past the last row; its actions leave the view and cursor where they are.
    /// </summary>
    public class BottomRowTests
    {
        private static KeyboardResult Press(KeyboardModel model, params KeyInput[] inputs)
        {
            var result = KeyboardResult.None;
            foreach (var input in inputs) result = model.Apply(input);
            return result;
        }

        private static KeyboardModel InLetters(string text = "")
        {
            var model = new KeyboardModel(text);
            Press(model, Yellow);
            return model;
        }

        [Fact]
        public void Two_steps_down_from_the_middle_reach_the_bottom_row_and_up_leaves_it()
        {
            var model = InLetters();
            Press(model, Down);
            Assert.False(model.IsOnBottomRow);
            Press(model, Down);
            Assert.True(model.IsOnBottomRow);
            Assert.Equal(KeyboardResult.None, model.Apply(Down));
            Press(model, Up);
            Assert.Equal(2, model.Row);
        }

        [Fact]
        public void Green_on_the_middle_cell_deletes_and_stays_on_the_bottom_row()
        {
            var model = InLetters("abc");
            Press(model, Down, Down);
            Assert.Equal((int) BottomKey.Delete, model.Column);
            Press(model, Green, Green);
            Assert.Equal("a", model.Text);
            Assert.True(model.IsOnBottomRow);
            Assert.Equal(KeyboardView.Grid, model.View);
        }

        [Fact]
        public void Colored_buttons_pick_space_delete_and_shift_directly()
        {
            var model = InLetters("ab");
            Press(model, Down, Down);
            Press(model, Yellow);
            Assert.Equal("ab ", model.Text);
            Press(model, Blue, Blue);
            Assert.Equal("a", model.Text);
            Press(model, Orange);
            Assert.True(model.ShiftArmed);
        }

        [Fact]
        public void Shift_capitalizes_only_the_next_letter()
        {
            var model = InLetters();
            Press(model, Down, Down, Orange, Up, Up);   // shift, back to the middle row
            Press(model, Blue, Yellow);                 // M
            Press(model, Blue, Yellow);                 // m
            Assert.Equal("Mm", model.Text);
            Assert.False(model.ShiftArmed);
        }

        [Fact]
        public void Shift_twice_turns_it_off_and_symbols_keep_it_armed()
        {
            var model = new KeyboardModel();
            Press(model, Orange);                  // symbols
            Press(model, Down, Down, Orange, Orange);
            Assert.False(model.ShiftArmed);
            Press(model, Orange, Up, Up);               // armed, back to the middle row
            Press(model, Blue, Blue);                   // '-'
            Assert.Equal("-", model.Text);
            Assert.True(model.ShiftArmed);
        }

        [Fact]
        public void The_grid_column_carries_over_to_the_bottom_row_and_back()
        {
            var model = InLetters();
            Press(model, Right, Down, Down);
            Assert.Equal((int) BottomKey.Shift, model.Column);
            Press(model, Left, Up);
            Assert.Equal(1, model.Column);
            Assert.Equal(2, model.Row);
        }

        [Fact]
        public void The_kick_cycles_the_bottom_row_too()
        {
            var model = InLetters("x");
            Press(model, Down, Down, CycleColumn, CycleColumn);
            Assert.Equal((int) BottomKey.Space, model.Column);
            Press(model, Green);
            Assert.Equal("x ", model.Text);
        }

        [Fact]
        public void The_bottom_row_is_there_at_the_root_and_in_a_group()
        {
            var root = new KeyboardModel("ab");
            Press(root, Down);
            Assert.True(root.IsOnBottomRow);
            Assert.Equal((int) BottomKey.Space, root.Column); // under Letters, where the root's highlight was
            Press(root, Right, Green);                         // delete
            Assert.Equal("a", root.Text);
            Assert.Equal(KeyboardView.Root, root.View);

            var group = InLetters();
            Press(group, Green, Down, Down);            // MNO, then the bottom row
            Assert.True(group.IsOnBottomRow);
            Press(group, Yellow);
            Assert.Equal(" ", group.Text);
            Assert.Equal(KeyboardView.Group, group.View);
        }

        [Fact]
        public void Red_on_the_bottom_row_goes_back_like_anywhere_else_in_that_view()
        {
            var model = InLetters();
            Press(model, Down, Down);
            Assert.Equal(KeyboardResult.Changed, model.Apply(Red));
            Assert.Equal(KeyboardView.Root, model.View);
            Assert.Equal(RootItem.Letters, model.RootSelection);
        }

        [Fact]
        public void Space_respects_the_length_limit()
        {
            var model = new KeyboardModel("ab", maxLength: 2);
            Press(model, Down, Down);
            Assert.Equal(KeyboardResult.None, model.Apply(Yellow));
            Assert.Equal("ab", model.Text);
        }

        [Fact]
        public void In_a_group_one_step_down_reaches_the_bottom_row_and_the_column_carries_over()
        {
            var model = new KeyboardModel();
            Press(model, Yellow, Green, Right); // MNO, 'o'
            Assert.Equal(KeyboardResult.Changed, model.Apply(Down));
            Assert.True(model.IsOnBottomRow);
            Assert.Equal((int) BottomKey.Shift, model.Column);
            Assert.Equal(KeyboardResult.None, model.Apply(Down));
            Press(model, Left, Up);
            Assert.False(model.IsOnBottomRow);
            Assert.Equal(1, model.Column);         // 'n'
            Assert.Equal(KeyboardResult.None, model.Apply(Up));
        }
    }
}
