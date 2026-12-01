using System;
using TrackpadCameraControl.Rewrite;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    /// <summary>
    /// Reflection on stand-in objects: vector components and the Options panel call. Handles into
    /// the game itself (the mod's GameInternals) are checked in the game.
    /// </summary>
    public sealed class GameReflectionTests
    {
        private struct FakeVector
        {
#pragma warning disable CS0649 // set through reflection
            public float x;
            public float y;
            public float z;
#pragma warning restore CS0649
        }

        private sealed class FakePanel
        {
            public string Selected;

            private void SelectMod(string name)
            {
                Selected = name;
            }
        }

        private sealed class ThrowingPanel
        {
            private void SelectMod(string name)
            {
                throw new InvalidOperationException(name);
            }
        }

        [Fact]
        public void Vectors_With_replaces_one_component_and_Get_reads_it()
        {
            object v = new FakeVector();
            v = GameReflection.Vectors.With(v, typeof(FakeVector), 0, 1f);
            v = GameReflection.Vectors.With(v, typeof(FakeVector), 1, 2f);
            v = GameReflection.Vectors.With(v, typeof(FakeVector), 2, 3f);

            Assert.Equal(1f, GameReflection.Vectors.Get(v, 0));
            Assert.Equal(2f, GameReflection.Vectors.Get(v, 1));
            Assert.Equal(3f, GameReflection.Vectors.Get(v, 2));
        }

        [Fact]
        public void Vectors_With_creates_the_vector_when_given_null()
        {
            object v = GameReflection.Vectors.With(null, typeof(FakeVector), 1, 5f);

            Assert.IsType<FakeVector>(v);
            Assert.Equal(5f, GameReflection.Vectors.Get(v, 1));
        }

        [Fact]
        public void Vectors_Get_is_NaN_for_null_or_a_type_without_the_component()
        {
            Assert.True(float.IsNaN(GameReflection.Vectors.Get(null, 0)));
            Assert.True(float.IsNaN(GameReflection.Vectors.Get("not a vector", 0)));
        }

        [Fact]
        public void OptionsPanel_SelectMod_calls_the_private_method()
        {
            var panel = new FakePanel();

            Assert.True(GameReflection.SelectMod(panel, "My Mod"));
            Assert.Equal("My Mod", panel.Selected);
        }

        [Fact]
        public void OptionsPanel_SelectMod_is_false_without_a_panel_or_the_method()
        {
            Assert.False(GameReflection.SelectMod(null, "x"));
            Assert.False(GameReflection.SelectMod(new object(), "x"));
        }

        [Fact]
        public void TrySelectMod_swallows_what_the_panel_throws()
        {
            Assert.False(GameReflection.TrySelectMod(new ThrowingPanel(), "x"));
        }
    }
}
