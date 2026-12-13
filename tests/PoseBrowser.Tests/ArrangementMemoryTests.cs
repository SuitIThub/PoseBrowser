using HS2SandboxPlugin.PoseBrowserNext.Model;
using HS2SandboxPlugin.PoseBrowserNext.Model.Suggest;
using Xunit;

namespace PoseBrowser.Tests
{
    public sealed class ArrangementMemoryTests
    {
        private static Placement P(float x, float yawDeg = 0) => new Placement(new V3(x, 0, 0), Q.FromEuler(new V3(0, yawDeg, 0)));

        [Fact]
        public void Group_without_layout_returns_to_own_arrangement()
        {
            var m = new ArrangementMemory();
            m.BeforeLayoutMove(1, P(0));
            m.AfterLayoutMove(1, P(5, 90));
            Assert.True(m.TryTakeReturn(1, P(5, 90), out var own));
            Assert.True(own.Near(P(0)));
            Assert.Equal(0, m.Count);
        }

        [Fact]
        public void Two_layouts_in_a_row_keep_the_first_own_arrangement()
        {
            var m = new ArrangementMemory();
            m.BeforeLayoutMove(1, P(0));
            m.AfterLayoutMove(1, P(5));
            m.BeforeLayoutMove(1, P(5));   // still where the first layout put it
            m.AfterLayoutMove(1, P(8));
            Assert.True(m.TryTakeReturn(1, P(8), out var own));
            Assert.True(own.Near(P(0)));
        }

        [Fact]
        public void User_moved_character_keeps_its_place()
        {
            var m = new ArrangementMemory();
            m.BeforeLayoutMove(1, P(0));
            m.AfterLayoutMove(1, P(5));
            Assert.False(m.TryTakeReturn(1, P(6), out _)); // moved by hand after the layout
            Assert.Equal(0, m.Count);
        }

        [Fact]
        public void User_move_between_layouts_becomes_the_new_own_arrangement()
        {
            var m = new ArrangementMemory();
            m.BeforeLayoutMove(1, P(0));
            m.AfterLayoutMove(1, P(5));
            m.BeforeLayoutMove(1, P(3));   // moved by hand to 3, then the next layout
            m.AfterLayoutMove(1, P(8));
            Assert.True(m.TryTakeReturn(1, P(8), out var own));
            Assert.True(own.Near(P(3)));
        }

        [Fact]
        public void Rotation_alone_counts_as_moved()
        {
            var m = new ArrangementMemory();
            m.BeforeLayoutMove(1, P(0));
            m.AfterLayoutMove(1, P(5, 90));
            Assert.False(m.TryTakeReturn(1, P(5, 120), out _));
        }

        [Fact]
        public void Unknown_or_unmoved_characters_do_not_return()
        {
            var m = new ArrangementMemory();
            Assert.False(m.TryTakeReturn(1, P(0), out _));
            m.BeforeLayoutMove(2, P(1));
            m.AfterLayoutMove(2, P(1)); // layout left it where it was
            Assert.False(m.TryTakeReturn(2, P(1), out _));
        }

        [Fact]
        public void Characters_are_independent()
        {
            var m = new ArrangementMemory();
            m.BeforeLayoutMove(1, P(0));
            m.AfterLayoutMove(1, P(5));
            m.BeforeLayoutMove(2, P(10));
            m.AfterLayoutMove(2, P(12));
            Assert.True(m.TryTakeReturn(2, P(12), out var own2));
            Assert.True(own2.Near(P(10)));
            Assert.Equal(1, m.Count);
        }
    }
}
