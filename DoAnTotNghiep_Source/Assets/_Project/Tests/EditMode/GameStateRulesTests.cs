using MushroomHollow.Core;
using NUnit.Framework;

namespace MushroomHollow.Tests.EditMode
{
    public class GameStateRulesTests
    {
        [TestCase(GameState.Boot, GameState.MainMenu)]
        [TestCase(GameState.MainMenu, GameState.Hub)]
        [TestCase(GameState.Hub, GameState.Run)]
        [TestCase(GameState.Hub, GameState.MainMenu)]
        [TestCase(GameState.Run, GameState.RunSummary)]
        [TestCase(GameState.Run, GameState.Paused)]
        [TestCase(GameState.Paused, GameState.Run)]
        [TestCase(GameState.Paused, GameState.RunSummary)]
        [TestCase(GameState.Paused, GameState.MainMenu)]
        [TestCase(GameState.RunSummary, GameState.Hub)]
        public void AllowedTransitions(GameState from, GameState to)
        {
            Assert.IsTrue(GameStateRules.CanTransition(from, to));
        }

        [TestCase(GameState.Boot, GameState.Run)]
        [TestCase(GameState.MainMenu, GameState.Run)]
        [TestCase(GameState.Hub, GameState.Paused)]
        [TestCase(GameState.Run, GameState.Hub)]
        [TestCase(GameState.RunSummary, GameState.Run)]
        [TestCase(GameState.Run, GameState.Run)]
        public void ForbiddenTransitions(GameState from, GameState to)
        {
            Assert.IsFalse(GameStateRules.CanTransition(from, to));
        }

        [Test]
        public void OverlayStates()
        {
            Assert.IsTrue(GameStateRules.IsOverlay(GameState.Paused));
            Assert.IsTrue(GameStateRules.IsOverlay(GameState.RunSummary));
            Assert.IsFalse(GameStateRules.IsOverlay(GameState.Run));
            Assert.IsFalse(GameStateRules.IsOverlay(GameState.Hub));
        }
    }
}
