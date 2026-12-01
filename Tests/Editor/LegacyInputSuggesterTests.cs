using NUnit.Framework;

using Wagenheimer.RewiredHelper.Editor;

namespace Wagenheimer.RewiredHelper.Tests
{
    /// <summary>Per-line suggestion and one-click rewrite of the "Legacy Input is reachable by every device" finding.</summary>
    public class LegacyInputSuggesterTests
    {
        private const string GamePath = "Assets/Game/Scripts/Splash.cs";

        [TestCase("if (Input.anyKeyDown && ready) Skip();", "if (RewiredInputManager.GetAnyButtonDown() && ready) Skip();")]
        [TestCase("if (Input.anyKey) Turbo = 5;", "if (RewiredInputManager.GetAnyButton()) Turbo = 5;")]
        [TestCase("var ray = cam.ScreenPointToRay(Input.mousePosition);", "var ray = cam.ScreenPointToRay(RewiredInputManager.RewiredMousePosition);")]
        [TestCase("if (Input.GetMouseButtonDown(0)) Click();", "if (RewiredInputManager.GetMouseButtonDown(0)) Click();")]
        [TestCase("if (Input.GetButtonUp(\"Jump\")) Land();", "if (RewiredInputManager.GetButtonUp(\"Jump\")) Land();")]
        [TestCase("x = Input.GetAxisRaw(\"Horizontal\");", "x = RewiredInputManager.GetAxisRaw(\"Horizontal\");")]
        public void DropInCalls_AreReplacedOnTheSameLine(string line, string expected)
        {
            var suggestion = LegacyInputSuggester.Suggest(GamePath, line);

            Assert.AreEqual(LegacyLineKind.Replace, suggestion.Kind);
            Assert.AreEqual(expected, suggestion.FixedLine);
        }

        [TestCase("if (Input.GetKeyDown(KeyCode.F5)) Time.timeScale = 5;")]
        [TestCase("if (isCheatEnabled && Input.GetKeyDown(KeyCode.U)) Add();")]
        [TestCase("if (Input.GetKey(KeyCode.LeftControl)) Qtde += 1;")]
        [TestCase("if (Application.isEditor && Input.GetKeyDown(KeyCode.H)) Hint();")]
        public void DeveloperShortcuts_AreMarkedKeyboardOnly(string line)
        {
            var suggestion = LegacyInputSuggester.Suggest(GamePath, line);

            Assert.AreEqual(LegacyLineKind.DevShortcut, suggestion.Kind);
            StringAssert.EndsWith("// " + ProjectInputScanner.KeyboardOnlyLineMarker, suggestion.FixedLine);
            Assert.IsFalse(ProjectInputScanner.IsLegacyInputLine(suggestion.FixedLine, out _));
        }

        [Test]
        public void KeysInADevToolFolder_AreDevShortcuts()
        {
            var suggestion = LegacyInputSuggester.Suggest("Assets/Game/BoardEditor/Tool.cs", "if (Input.GetKeyDown(KeyCode.LeftArrow)) Prior();");

            Assert.AreEqual(LegacyLineKind.DevShortcut, suggestion.Kind);
        }

        [Test]
        public void GameplayKeys_NeedARewiredAction()
        {
            var suggestion = LegacyInputSuggester.Suggest(GamePath, "if (Input.GetKeyDown(KeyCode.Z)) Undo();");

            Assert.AreEqual(LegacyLineKind.GameplayKey, suggestion.Kind);
            StringAssert.Contains("Rewired action", suggestion.Suggestion);
        }

        [Test]
        public void MixedLines_WithAKeyLeft_AreNotRewrittenHalfway()
        {
            var suggestion = LegacyInputSuggester.Suggest(GamePath, "if (Input.anyKeyDown || Input.GetKeyDown(KeyCode.Z)) Go();");

            Assert.AreNotEqual(LegacyLineKind.Replace, suggestion.Kind);
        }
    }
}
