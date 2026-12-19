using Xunit;
using YargOnscreenKeyboard.Model;
using static YargOnscreenKeyboard.Model.KeyInput;

namespace YargOnscreenKeyboard.Tests
{
    /// <summary>
    /// Capitals: a shifted press (a long press on guitar and gamepad, the kick on drums) types a letter as a capital;
    /// an ordinary press types it as the case mode says (lowercase by default).
    /// </summary>
    public class CapitalTests
    {
        private static KeyboardModel InGroupMno(CaseMode mode = CaseMode.Lower)
        {
            var model = new KeyboardModel(caseMode: mode);
            model.Apply(Up);
            model.Apply(Green); // letters
            model.Apply(Green); // MNO, 'n' highlighted
            return model;
        }

        [Fact]
        public void A_plain_press_types_lowercase_and_a_shifted_press_a_capital()
        {
            var model = InGroupMno();
            model.Apply(Green);
            model.Apply(Green);
            model.Apply(Green, shifted: true);
            Assert.Equal("nN", model.Text);
        }

        [Fact]
        public void Shifted_colored_frets_type_capitals_too()
        {
            var model = InGroupMno();
            model.Apply(Orange, shifted: true);
            Assert.Equal("O", model.Text);
        }

        [Fact]
        public void Shift_overrides_word_capitals_only_upward()
        {
            var model = InGroupMno(CaseMode.Words);
            model.Apply(Green);                     // first letter: capital by word rule
            model.Apply(Green);
            model.Apply(Green, shifted: true);      // mid-word, but shifted
            model.Apply(Green);
            model.Apply(Green);                     // mid-word, plain
            Assert.Equal("NNn", model.Text);
        }

        [Fact]
        public void Shift_does_nothing_outside_a_group_or_to_symbols()
        {
            var model = new KeyboardModel();
            model.Apply(Up, shifted: true);
            Assert.Equal(KeyboardResult.Changed, model.Apply(Green, shifted: true)); // opens letters like plain Green
            Assert.Equal(KeyboardView.Grid, model.View);

            var symbols = new KeyboardModel();
            symbols.Apply(Down);
            symbols.Apply(Green);
            symbols.Apply(Up);
            symbols.Apply(Yellow);
            symbols.Apply(Yellow, shifted: true); // '1'
            Assert.Equal("1", symbols.Text);
        }

        [Fact]
        public void Type_picks_a_character_of_the_open_group_by_position()
        {
            var model = InGroupMno();
            Assert.Equal(KeyboardResult.Changed, model.Type(0, shifted: true));
            Assert.Equal("M", model.Text);
            Assert.Equal(KeyboardView.Grid, model.View);
            Assert.Equal(KeyboardResult.None, model.Type(0, shifted: false)); // not in a group any more
        }

        [Fact]
        public void Lower_is_the_default_case_mode()
        {
            var model = new KeyboardModel();
            model.Apply(Up);
            model.Apply(Green);
            model.Apply(Green);
            model.Apply(Green);
            Assert.Equal("n", model.Text);
        }
    }
}
