using NUnit.Framework;
using UnityEngine;
using Wagenheimer.RewiredHelper.Editor;
using Wagenheimer.RewiredHelper.UI;

namespace Wagenheimer.RewiredHelper.Tests
{
    public class DialogTests
    {
        private GameObject _panel;

        [SetUp]
        public void SetUp()
        {
            ModalDialogStack.Modals.Clear();
            _panel = new GameObject("panel", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            ModalDialogStack.Modals.Clear();
            Object.DestroyImmediate(_panel);
        }

        [Test]
        public void HasModals_ReflectsTheStack()
        {
            var dialog = _panel.AddComponent<Dialog>();
            Assert.IsFalse(Dialogs.HasModals);

            ModalDialogStack.Modals.Add(dialog);

            Assert.IsTrue(Dialogs.HasModals);
        }

        [Test]
        public void Enabling_KeepsAuthoredSpriteAlpha()
        {
            var child = new GameObject("sprite", typeof(SpriteRenderer));
            child.transform.SetParent(_panel.transform);
            var sprite = child.GetComponent<SpriteRenderer>();
            sprite.color = new Color(1, 1, 1, 0.4f);
            _panel.SetActive(false);
            var dialog = _panel.AddComponent<Dialog>();
            dialog.UseFadeSpriteRenderers = true;

            _panel.SetActive(true);

            Assert.AreEqual(0.4f, sprite.color.a, 0.001f);
        }

        [Test]
        public void AdaptDialog_WithoutCanvasGroup_KeepsTheScaleIn()
        {
            var dialog = _panel.AddComponent<Dialog>();

            LegacyDialogMigrator.AdaptDialog(dialog, new LegacyDialogMigrator.LegacyTraits(true, true), hadCanvasGroup: false);

            Assert.AreEqual(ShowDialogEffect.Scale, dialog.ShowEffect);
            Assert.AreEqual(0f, dialog.StartScale);
        }

        [Test]
        public void LegacyTraits_ReadsTheLegacySource()
        {
            var traits = LegacyDialogMigrator.LegacyTraits.From(new[] { "// SpriteRenderer\n t.DOScale(1, 1);" });

            Assert.IsTrue(traits.ScalesPanelsWithoutCanvasGroup);
            Assert.IsFalse(traits.FadesSprites);
        }
    }
}
