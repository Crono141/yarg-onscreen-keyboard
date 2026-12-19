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
        public void Opens_at_the_root_with_the_middle_row_highlighted()
        {
            var model = new KeyboardModel();
            Assert.Equal(KeyboardView.Root, model.View);
            Assert.Equal(1, model.Row);
            Assert.Equal(RootItem.Done, KeyboardLayout.Root[model.Row]);
        }

        [Fact]
        public void Green_on_the_middle_root_row_finishes()
        {
            var model = new KeyboardModel("abc");
            Assert.Equal(KeyboardResult.Done, model.Apply(Green));
            Assert.Equal("abc", model.Text);
        }

        [Fact]
        public void Strum_up_and_green_opens_the_letters_grid_in_the_middle()
        {
            var model = new KeyboardModel();
            Assert.Equal(KeyboardResult.Changed, Press(model, Up, Green));
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Same(KeyboardLayout.Letters, model.Grid);
            Assert.Equal(1, model.Row);
            Assert.Equal(1, model.Column);
        }

        [Fact]
        public void Strum_down_and_green_opens_numbers_and_symbols()
        {
            var model = new KeyboardModel();
            Press(model, Down, Green);
            Assert.Same(KeyboardLayout.Symbols, model.Grid);
        }

        [Fact]
        public void A_colored_fret_opens_that_column_in_the_highlighted_row()
        {
            var model = new KeyboardModel();
            Press(model, Up, Green, Up, Orange);
            Assert.Equal(KeyboardView.Group, model.View);
            Assert.Equal("ghi", model.Group);
            Assert.Equal(1, model.Row); // 'h' highlighted
        }

        [Fact]
        public void Strum_and_green_in_a_group_types_the_highlighted_character_and_returns_to_the_grid()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Lower);
            Press(model, Up, Green, Blue, Up, Green); // MNO, strum up to M
            Assert.Equal("m", model.Text);
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Equal(1, model.Row);
            Assert.Equal(1, model.Column);
        }

        [Fact]
        public void A_colored_fret_in_a_group_types_that_character_directly()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Lower);
            Press(model, Up, Green, Blue, Orange); // MNO -> o
            Assert.Equal("o", model.Text);
        }

        [Fact]
        public void Types_iron_maiden_with_words_case()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Words);
            Press(model, Up, Green);               // letters grid
            Press(model, Up, Orange, Orange);      // I
            Press(model, Orange, Orange);          // r
            Press(model, Blue, Orange);            // o
            Press(model, Blue, Blue);              // n
            Press(model, Down, Orange, Orange);    // space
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
            Assert.Equal(KeyboardResult.Changed, model.Apply(Up));
            Assert.Equal(KeyboardResult.None, model.Apply(Up));
            Assert.Equal(0, model.Row);
            Press(model, Down, Down, Down, Down, Down);
            Assert.Equal(KeyboardModel.BottomRow, model.Row);
        }

        [Fact]
        public void Left_and_right_move_the_column_and_green_opens_it()
        {
            var model = new KeyboardModel();
            Press(model, Up, Green, Left);
            Assert.Equal(0, model.Column);
            Assert.Equal(KeyboardResult.None, model.Apply(Left));
            Press(model, Green);
            Assert.Equal("jkl", model.Group);
        }

        [Fact]
        public void Green_in_the_grid_without_moving_opens_the_middle_cell()
        {
            var model = new KeyboardModel();
            Press(model, Up, Green, Green);
            Assert.Equal("mno", model.Group);
        }

        [Fact]
        public void Red_goes_back_one_view_and_lands_on_done_at_the_root()
        {
            var model = new KeyboardModel();
            Press(model, Up, Green, Down, Yellow); // group STU
            Assert.Equal(KeyboardResult.Changed, model.Apply(Red));
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Equal(2, model.Row);
            Assert.Equal(0, model.Column);

            Assert.Equal(KeyboardResult.Changed, model.Apply(Red));
            Assert.Equal(KeyboardView.Root, model.View);
            Assert.Equal(RootItem.Done, KeyboardLayout.Root[model.Row]);
        }

        [Fact]
        public void Red_then_green_finishes_from_the_grid()
        {
            // Start is taken by YARG's overshell on nightly, so this is the main way to finish.
            var model = new KeyboardModel(caseMode: CaseMode.Lower);
            Press(model, Up, Green, Blue, Blue);
            Assert.Equal(KeyboardResult.Done, Press(model, Red, Green));
            Assert.Equal("n", model.Text);
        }

        [Fact]
        public void Red_twice_from_the_grid_cancels()
        {
            var model = new KeyboardModel("old");
            Press(model, Up, Green, Blue, Blue);
            Assert.Equal(KeyboardResult.Cancelled, Press(model, Red, Red));
            Assert.Equal("old", model.Text);
        }

        [Fact]
        public void Red_at_the_root_cancels_and_restores_the_original_text()
        {
            var model = new KeyboardModel("Metal");
            Press(model, Select, Select, Up, Green, Blue, Yellow);
            Assert.Equal("Metm", model.Text);
            Press(model, Red); // grid -> root
            Assert.Equal(KeyboardResult.Cancelled, model.Apply(Red));
            Assert.Equal("Metal", model.Text);
        }

        [Fact]
        public void Select_deletes_the_last_character_from_any_view()
        {
            var model = new KeyboardModel("ab");
            Assert.Equal(KeyboardResult.Changed, model.Apply(Select));
            Press(model, Up, Green, Blue);
            Assert.Equal(KeyboardResult.Changed, model.Apply(Select));
            Assert.Equal("", model.Text);
            Assert.Equal(KeyboardResult.None, model.Apply(Select));
            Assert.Equal(KeyboardView.Group, model.View);
        }

        [Fact]
        public void Start_finishes_from_any_view()
        {
            var model = new KeyboardModel("x");
            Press(model, Up, Green, Blue);
            Assert.Equal(KeyboardResult.Done, model.Apply(Start));
            Assert.Equal("x", model.Text);
        }

        [Fact]
        public void Symbols_are_typed_as_they_are()
        {
            var model = new KeyboardModel(caseMode: CaseMode.Upper);
            Press(model, Down, Green);           // symbols grid
            Press(model, Up, Yellow, Yellow);    // 1
            Press(model, Blue, Orange);          // &
            Press(model, Down, Orange, Yellow);  // space
            Assert.Equal("1& ", model.Text);
        }

        [Fact]
        public void Words_case_capitalizes_after_a_space_only()
        {
            var model = new KeyboardModel("ac", caseMode: CaseMode.Words);
            Press(model, Up, Green, Up, Yellow, Yellow); // a
            Assert.Equal("aca", model.Text);
        }

        [Fact]
        public void Max_length_stops_typing_but_still_returns_to_the_grid()
        {
            var model = new KeyboardModel("ab", maxLength: 2);
            Assert.True(model.IsFull);
            Press(model, Up, Green, Blue, Blue);
            Assert.Equal("ab", model.Text);
            Assert.Equal(KeyboardView.Grid, model.View);
        }

        [Fact]
        public void Every_grid_cell_has_three_characters_and_letters_cover_the_alphabet()
        {
            foreach (var grid in new[] { KeyboardLayout.Letters, KeyboardLayout.Symbols })
                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                        Assert.Equal(3, grid.Cell(r, c).Length); // groups are three rows, so the bottom row is always row 3

            var letters = string.Concat(Enumerable.Range(0, 9).Select(i => KeyboardLayout.Letters.Cell(i / 3, i % 3)));
            Assert.Equal("abcdefghijklmnopqrstuvwxyz ", letters);
        }
    }
}
