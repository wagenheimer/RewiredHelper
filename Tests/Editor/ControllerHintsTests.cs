using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using UnityEditor;
using UnityEditor.Events;

using UnityEngine;
using UnityEngine.Events;

using Wagenheimer.RewiredHelper.Editor;
using Wagenheimer.RewiredHelper.UI;

namespace Wagenheimer.RewiredHelper.Tests
{
    public class ControllerHintsTests
    {
        private GameObject _root, _dialog;
        private RewiredInputManager _manager;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("manager");
            _root.SetActive(false); // no Awake: the manager is a singleton that needs Rewired
            _manager = _root.AddComponent<RewiredInputManager>();
            _manager.OnShowControllerHelp = new UnityEvent();
            _dialog = new GameObject("dialog", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_dialog);
        }

        [Test]
        public void Defaults_OnlyUseActionsOfTheProject()
        {
            var hints = ControllerHintsDefaults.For(new HashSet<string> { "MouseX", "BackButton", "Jump" });

            CollectionAssert.AreEqual(new[] { "MouseX", "BackButton" }, hints.Select(h => h.action));
        }

        [Test]
        public void Defaults_NeverRepeatATerm()
        {
            var hints = ControllerHintsDefaults.For(null);

            CollectionAssert.AllItemsAreUnique(hints.Select(h => h.term));
        }

        [Test]
        public void Defaults_HaveEveryTermTranslated()
        {
            foreach (var hint in ControllerHintsDefaults.For(null))
                Assert.AreEqual(12, ControllerHintsDefaults.Translations[hint.term].Count, hint.term);
        }

        [Test]
        public void OldRows_JoinTheAxesOfAStick()
        {
            var hints = ControllerHintsDefaults.FromOldRows(new[]
            {
                new ControllerHintsDefaults.OldRow("MouseX+MouseY"), new ControllerHintsDefaults.OldRow("AimX"),
                new ControllerHintsDefaults.OldRow("AimY"), new ControllerHintsDefaults.OldRow("BackButton")
            });

            CollectionAssert.AreEqual(new[] { "MouseX", "AimX", "BackButton" }, hints.Select(h => h.action));
        }

        [Test]
        public void OldRows_KeepTheirTextAndTerm()
        {
            var hint = ControllerHintsDefaults.FromOldRows(new[] { new ControllerHintsDefaults.OldRow("BackButton", "GO BACK", "goback") }).Single();

            Assert.AreEqual("Go back", hint.label);
            Assert.AreEqual("goback", hint.term);
        }

        [Test]
        public void OldRows_UnknownActionGetsAReadableName()
        {
            var hint = ControllerHintsDefaults.FromOldRows(new[] { new ControllerHintsDefaults.OldRow("MoveCameraLeft") }).Single();

            Assert.AreEqual("Move Camera Left", hint.label);
        }

        [TestCase("", null, "menu", true)]
        [TestCase("level", "Level", "menu", true)]
        [TestCase("menu", null, "Menu", true)]
        [TestCase("level", null, "menu", false)]
        public void Hint_AppliesToItsContextOrScene(string context, string current, string scene, bool expected)
        {
            Assert.AreEqual(expected, new ControllerHint("A", "", "A", context: context).AppliesTo(current, scene));
        }

        [Test]
        public void Migration_AddsThePanelAndDisconnectsTheDialog()
        {
            UnityEventTools.AddBoolPersistentListener(_manager.OnShowControllerHelp, _dialog.SetActive, true);
            var builder = _dialog.AddComponent<ControllerHelpRowBuilder>();
            builder.ActionNames.AddRange(new[] { "BackButton", "MenuButton" });
            var report = new ControllerHintsSetup.Report();

            bool hasChanged = ControllerHintsSetup.Apply(_manager, new[] { builder }, false, report, out var panel);

            Assert.IsTrue(hasChanged);
            Assert.AreEqual(_root.transform, panel.transform.parent);
            CollectionAssert.AreEqual(new[] { "BackButton", "MenuButton" }, panel.Hints.Select(h => h.action));
            Assert.AreEqual(0, _manager.OnShowControllerHelp.GetPersistentEventCount());
            Assert.IsTrue(_dialog != null, "the dialog must not be deleted");
        }

        [Test]
        public void Migration_WithoutRows_UsesTheStandardLines()
        {
            // The stock formController dialog: buttons painted in the art, no ControllerHelpRowBuilder.
            UnityEventTools.AddBoolPersistentListener(_manager.OnShowControllerHelp, _dialog.SetActive, true);
            var report = new ControllerHintsSetup.Report();

            ControllerHintsSetup.Apply(_manager, new ControllerHelpRowBuilder[0], false, report, out var panel);

            Assert.IsNotEmpty(panel.Hints);
            Assert.AreEqual(0, report.HintsFromDialog);
            Assert.AreEqual(1, report.Disconnected.Count);
        }

        [Test]
        public void Migration_KeepsAListenerThatOpensNothing()
        {
            UnityEventTools.AddStringPersistentListener(_manager.OnShowControllerHelp, _dialog.BroadcastMessage, "x");
            var report = new ControllerHintsSetup.Report();

            ControllerHintsSetup.Apply(_manager, new ControllerHelpRowBuilder[0], true, report, out _);

            Assert.AreEqual(1, _manager.OnShowControllerHelp.GetPersistentEventCount());
            Assert.AreEqual(1, report.Kept.Count);
        }

        [Test]
        public void Migration_Twice_ChangesNothingTheSecondTime()
        {
            ControllerHintsSetup.Apply(_manager, new ControllerHelpRowBuilder[0], false, new ControllerHintsSetup.Report(), out _);

            Assert.IsFalse(ControllerHintsSetup.Apply(_manager, new ControllerHelpRowBuilder[0], true, new ControllerHintsSetup.Report(), out _));
        }

        [Test]
        public void Migration_KeepsAListenerThatHidesSomething()
        {
            UnityEventTools.AddBoolPersistentListener(_manager.OnShowControllerHelp, _dialog.SetActive, false);
            var report = new ControllerHintsSetup.Report();

            ControllerHintsSetup.Apply(_manager, new ControllerHelpRowBuilder[0], true, report, out _);

            Assert.IsFalse(ControllerHintsSetup.HasOldDialog(_manager));
            CollectionAssert.AreEqual(new[] { "dialog.SetActive(false)" }, report.Kept);
        }

        [Test]
        public void MigrateLoaded_DialogInTheSceneOfAPrefabManager_ChangesOnlyTheScene() => WithPrefab(_root, instance =>
        {
            var manager = instance.GetComponent<RewiredInputManager>();
            UnityEventTools.AddBoolPersistentListener(manager.OnShowControllerHelp, _dialog.SetActive, true);
            _dialog.AddComponent<ControllerHelpRowBuilder>().ActionNames.Add("Jump");

            var report = ControllerHintsSetup.MigrateLoaded(manager);

            Assert.AreEqual("the open scene", report.Where);
            Assert.AreEqual("Jump", instance.GetComponentInChildren<ControllerHintsPanel>(true).Hints.Single().action);
            Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponentInChildren<ControllerHintsPanel>(true));
        });

        [Test]
        public void MigrateLoaded_DialogInsideThePrefab_ChangesThePrefab()
        {
            _dialog.transform.SetParent(_root.transform);
            _dialog.AddComponent<ControllerHelpRowBuilder>().ActionNames.Add("Jump");
            UnityEventTools.AddBoolPersistentListener(_manager.OnShowControllerHelp, _dialog.SetActive, true);

            WithPrefab(_root, instance =>
            {
                var report = ControllerHintsSetup.MigrateLoaded(instance.GetComponent<RewiredInputManager>());

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                Assert.AreEqual(PrefabPath, report.Where);
                Assert.AreEqual("Jump", prefab.GetComponentInChildren<ControllerHintsPanel>(true).Hints.Single().action);
                Assert.IsFalse(ControllerHintsSetup.HasOldDialog(prefab.GetComponent<RewiredInputManager>()));
                Assert.AreEqual(1, instance.GetComponentsInChildren<ControllerHintsPanel>(true).Length);
            });
        }

        [Test]
        public void MigrateLoaded_PanelAddedInTheScene_AddsNoSecondPanel() => WithPrefab(_root, instance =>
        {
            var manager = instance.GetComponent<RewiredInputManager>();
            ControllerHintsSetup.Apply(manager, new ControllerHelpRowBuilder[0], false, new ControllerHintsSetup.Report(), out _);

            ControllerHintsSetup.MigrateLoaded(manager);

            Assert.AreEqual(1, instance.GetComponentsInChildren<ControllerHintsPanel>(true).Length);
        });

        private const string PrefabPath = "Assets/__ControllerHintsTest.prefab";

        private static void WithPrefab(GameObject source, System.Action<GameObject> test)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, PrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            // Only the instance stays in the scene as a manager with its dialog.
            Object.DestroyImmediate(source.GetComponent<RewiredInputManager>());
            foreach (var old in source.GetComponentsInChildren<ControllerHelpRowBuilder>(true)) Object.DestroyImmediate(old);
            try { test(instance); }
            finally
            {
                Object.DestroyImmediate(instance);
                AssetDatabase.DeleteAsset(PrefabPath);
            }
        }

        [TestCase(TextAnchor.LowerLeft, 0f, 0f)]
        [TestCase(TextAnchor.UpperRight, 1f, 1f)]
        [TestCase(TextAnchor.MiddleCenter, 0.5f, 0.5f)]
        public void Corner_BecomesTheAnchor(TextAnchor corner, float x, float y)
        {
            Assert.AreEqual(new Vector2(x, y), ControllerHintsPanel.AnchorOf(corner));
        }
    }
}
