using System.Linq;
using Xunit;
using YargOnscreenKeyboard.Model;
using static YargOnscreenKeyboard.Model.KeyInput;

namespace YargOnscreenKeyboard.Tests
{
    public class KeyboardModelTests
    {
        private static KeyboardResult Press(KeyboardModel model, params KeyInput[] inputs)
        {
            var result = KeyboardResult.None;
            foreach (var input in inputs) result = model.Apply(input);
            return result;
        }

        [Fact]
        public void Opens_at_the_root_one_row_with_letters_highlighted()
        {
            var model = new KeyboardModel();
            Assert.Equal(KeyboardView.Root, model.View);
            Assert.Equal(1, model.Row);
            Assert.Equal(0, model.Column);
            Assert.Equal(RootItem.Letters, model.RootSelection);
            Assert.Equal(new[] { RootItem.Letters, RootItem.Clear, RootItem.Symbols }, KeyboardLayout.Root);
        }

        [Fact]
        public void At_the_root_yellow_blue_and_orange_open_letters_clear_and_symbols_with_one_press()
        {
            // Crono141, 2026-12-20: a guitar player's hand stays on Yellow / Blue / Orange from the first screen on.
            var letters = new KeyboardModel();
            Assert.Equal(KeyboardResult.Changed, letters.Apply(Yellow));
            Assert.Same(KeyboardLayout.Letters, letters.Grid);

            var clear = new KeyboardModel("abc");
            Assert.Equal(KeyboardResult.Changed, clear.Apply(Blue));
            Assert.Equal("", clear.Text);
            Assert.Equal(KeyboardView.Root, clear.View);
            Assert.Equal(KeyboardResult.None, clear.Apply(Blue));

            var symbols = new KeyboardModel();
            symbols.Apply(Orange);
            Assert.Same(KeyboardLayout.Symbols, symbols.Grid);
        }

        [Fact]
        public void Green_opens_the_highlighted_root_cell_and_left_right_move_it()
        {
            var model = new KeyboardModel("abc");
            Assert.Equal(KeyboardResult.None, model.Apply(Left));
            Press(model, Right, Green);           // Clear
            Assert.Equal("", model.Text);
            Press(model, Right, Green);           // Numbers & Symbols
            Assert.Same(KeyboardLayout.Symbols, model.Grid);
            Assert.Equal(KeyboardResult.None, new KeyboardModel().Apply(Up)); // the root is one row: nothing above it
        }

        [Fact]
        public void Strum_up_and_green_opens_the_letters_grid_in_the_middle()
        {
            var model = new KeyboardModel();
            Assert.Equal(KeyboardResult.Changed, Press(model, Yellow));
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Same(KeyboardLayout.Letters, model.Grid);
            Assert.Equal(1, model.Row);
            Assert.Equal(1, model.Column);
        }

        [Fact]
        public void Strum_down_and_green_opens_numbers_and_symbols()
        {
            var model = new KeyboardModel();
            Press(model, Orange);
            Assert.Same(KeyboardLayout.Symbols, model.Grid);
        }

        [Fact]
        public void A_colored_fret_opens_that_column_in_the_highlighted_row()
        {
            var model = new KeyboardModel();
            Press(model, Yellow, Up, Orange);
            Assert.Equal(KeyboardView.Group, model.View);
            Assert.Equal("ghi", model.Group);
            Assert.Equal(1, model.Column); // 'h' highlighted: a group's characters are side by side
        }

        [Fact]
        public void Left_and_green_in_a_group_types_the_highlighted_character_and_returns_to_the_grid()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Lower);
            Press(model, Yellow, Blue, Left, Green); // MNO, left to M
            Assert.Equal("m", model.Text);
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Equal(1, model.Row);
            Assert.Equal(1, model.Column);
        }

        [Fact]
        public void A_colored_fret_in_a_group_types_that_character_directly()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Lower);
            Press(model, Yellow, Blue, Orange); // MNO -> o
            Assert.Equal("o", model.Text);
        }

        [Fact]
        public void Types_iron_maiden_with_words_case()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Words);
            Press(model, Yellow);               // letters grid
            Press(model, Up, Orange, Orange);      // I
            Press(model, Orange, Orange);          // r
            Press(model, Blue, Orange);            // o
            Press(model, Blue, Blue);              // n
            Press(model, Down, Down, Yellow, Up, Up); // space, on the bottom row, then back to the middle row
            Press(model, Blue, Yellow);            // M
            Press(model, Up, Yellow, Yellow);      // a
            Press(model, Up, Orange, Orange);      // i
            Press(model, Up, Blue, Yellow);        // d
            Press(model, Up, Blue, Blue);          // e
            Press(model, Blue, Blue);              // n
            Assert.Equal(KeyboardResult.Done, model.Apply(Start));
            Assert.Equal("Iron Maiden", model.Text);
        }

        [Fact]
        public void Rows_clamp_instead_of_wrapping()
        {
            var model = new KeyboardModel();
            Assert.Equal(KeyboardResult.None, model.Apply(Up));      // the root is one row
            Assert.Equal(KeyboardResult.Changed, model.Apply(Down)); // its bottom row
            Assert.Equal(KeyboardResult.None, model.Apply(Down));
            Press(model, Up, Yellow, Up);                            // the letters grid's top row
            Assert.Equal(KeyboardResult.None, model.Apply(Up));
            Assert.Equal(0, model.Row);
            Press(model, Down, Down, Down, Down, Down);
            Assert.Equal(KeyboardModel.BottomRow, model.Row);
        }

        [Fact]
        public void Left_and_right_move_the_column_and_green_opens_it()
        {
            var model = new KeyboardModel();
            Press(model, Yellow, Left);
            Assert.Equal(0, model.Column);
            Assert.Equal(KeyboardResult.None, model.Apply(Left));
            Press(model, Green);
            Assert.Equal("jkl", model.Group);
        }

        [Fact]
        public void Green_in_the_grid_without_moving_opens_the_middle_cell()
        {
            var model = new KeyboardModel();
            Press(model, Yellow, Green);
            Assert.Equal("mno", model.Group);
        }

        [Fact]
        public void Red_goes_back_one_view_and_lands_on_the_grids_row_at_the_root()
        {
            var model = new KeyboardModel();
            Press(model, Yellow, Down, Yellow); // group STU
            Assert.Equal(KeyboardResult.Changed, model.Apply(Red));
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Equal(2, model.Row);
            Assert.Equal(0, model.Column);

            Assert.Equal(KeyboardResult.Changed, model.Apply(Red));
            Assert.Equal(KeyboardView.Root, model.View);
            Assert.Equal(RootItem.Letters, model.RootSelection);

            Press(model, Orange, Red); // symbols, and back
            Assert.Equal(RootItem.Symbols, model.RootSelection);
        }

        [Fact]
        public void Red_then_green_from_the_grid_reopens_it_and_never_clears()
        {
            var model = new KeyboardModel("abc");
            Press(model, Yellow);
            Assert.Equal(KeyboardResult.Changed, Press(model, Red, Green));
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Equal("abc", model.Text);
        }

        [Fact]
        public void Mashing_red_closes_the_keyboard_and_keeps_the_text()
        {
            // Crono141, 2026-12-19: the search filter must survive Red; Red on YARG's list clears it if wanted.
            var model = new KeyboardModel("old", caseMode: CaseMode.Lower);
            Press(model, Yellow, Blue, Blue);   // "oldn", back on the grid
            Press(model, Blue);                    // into MNO
            Assert.Equal(KeyboardResult.Done, Press(model, Red, Red, Red));
            Assert.Equal("oldn", model.Text);
        }

        [Fact]
        public void Select_deletes_the_last_character_from_any_view()
        {
            var model = new KeyboardModel("ab");
            Assert.Equal(KeyboardResult.Changed, model.Apply(Select));
            Press(model, Yellow, Blue);
            Assert.Equal(KeyboardResult.Changed, model.Apply(Select));
            Assert.Equal("", model.Text);
            Assert.Equal(KeyboardResult.None, model.Apply(Select));
            Assert.Equal(KeyboardView.Group, model.View);
        }

        [Fact]
        public void Start_finishes_from_any_view()
        {
            var model = new KeyboardModel("x");
            Press(model, Yellow, Blue);
            Assert.Equal(KeyboardResult.Done, model.Apply(Start));
            Assert.Equal("x", model.Text);
        }

        [Fact]
        public void Symbols_are_typed_as_they_are()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Upper);
            Press(model, Orange);           // symbols grid
            Press(model, Up, Yellow, Yellow);    // 1
            Press(model, Blue, Orange);          // &
            Press(model, Down, Orange, Yellow);  // _
            Press(model, Down, Orange, Orange);  // *
            Assert.Equal("1&_*", model.Text);
        }

        [Fact]
        public void Words_case_capitalizes_after_a_space_only()
        {
            var model = new KeyboardModel("ac", caseMode: CaseMode.Words);
            Press(model, Yellow, Up, Yellow, Yellow); // a
            Assert.Equal("aca", model.Text);
        }

        [Fact]
        public void Max_length_stops_typing_but_still_returns_to_the_grid()
        {
            var model = new KeyboardModel("ab", maxLength: 2);
            Assert.True(model.IsFull);
            Press(model, Yellow, Blue, Blue);
            Assert.Equal("ab", model.Text);
            Assert.Equal(KeyboardView.Grid, model.View);
        }

        [Fact]
        public void Grids_have_no_space_and_letters_cover_the_alphabet()
        {
            // Space is on the bottom row in every view, so no grid repeats it (a YARG developer's request, 2026-12-20).
            foreach (var grid in new[] { KeyboardLayout.Letters, KeyboardLayout.Symbols })
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        Assert.InRange(grid.Cell(r, c).Length, 1, 3);
                        Assert.DoesNotContain(' ', grid.Cell(r, c));
                    }

            var letters = string.Concat(Enumerable.Range(0, 9).Select(i => KeyboardLayout.Letters.Cell(i / 3, i % 3)));
            Assert.Equal("abcdefghijklmnopqrstuvwxyz", letters);
        }

        [Fact]
        public void The_yz_group_keeps_the_highlight_on_its_two_letters()
        {
            var model = new KeyboardModel();
            Press(model, Yellow, Down, Orange);   // letters, bottom row of the grid, open "yz"
            Assert.Equal("yz", model.Group);
            Press(model, Right, Right);
            Assert.Equal(1, model.Column);        // stops on z
            Press(model, CycleColumn);
            Assert.Equal(0, model.Column);        // the kick wraps from z to y
            Assert.Equal(KeyboardResult.None, model.Apply(Orange)); // nothing under Orange
            Press(model, Down, Right, Right, Up); // to SHIFT on the bottom row, then back up
            Assert.Equal(1, model.Column);        // lands on z
            Press(model, Green);
            Assert.Equal("z", model.Text);
        }
    }
}
