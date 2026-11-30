using System.Collections.Generic;

using NUnit.Framework;

using UnityEditor;

using Wagenheimer.RewiredHelper.Editor;

namespace Wagenheimer.RewiredHelper.Tests
{
    /// <summary>What "Fix All Safe Issues" may run, the per-project checklist and where migration backups go.</summary>
    public class RewiredFixSafetyTests
    {
        private static AuditResult Fixable(AuditSeverity severity = AuditSeverity.Warning) =>
            new AuditResult { Title = "T", Severity = severity, FixLabel = "Fix", Fix = () => { } };

        [Test]
        public void IsSafeFix_PlainWarningWithFix_IsSafe()
        {
            Assert.IsTrue(RewiredHelperAudit.IsSafeFix(Fixable()));
            Assert.IsTrue(RewiredHelperAudit.IsSafeFix(Fixable(AuditSeverity.Fail)));
        }

        [Test]
        public void IsSafeFix_ConfirmationOrOtherScenes_IsNeverSafe()
        {
            var confirm = Fixable();
            confirm.RequiresConfirmation = true;
            var scenes = Fixable();
            scenes.AffectsOtherScenes = true;

            Assert.IsFalse(RewiredHelperAudit.IsSafeFix(confirm));
            Assert.IsFalse(RewiredHelperAudit.IsSafeFix(scenes));
        }

        [Test]
        public void IsSafeFix_InfoOrNoFix_IsNotApplied()
        {
            Assert.IsFalse(RewiredHelperAudit.IsSafeFix(Fixable(AuditSeverity.Info)));
            Assert.IsFalse(RewiredHelperAudit.IsSafeFix(new AuditResult { Severity = AuditSeverity.Fail }));
        }

        [Test]
        public void IsSafeFix_DoesNotDependOnTheButtonLabel()
        {
            // The legacy-input migration once passed as "safe" because its label did not start with "Migrate".
            var migration = Fixable();
            migration.FixLabel = "Desativar Input Legado (MainBase)";
            migration.RequiresConfirmation = true;

            Assert.IsFalse(RewiredHelperAudit.IsSafeFix(migration));
        }

        [Test]
        public void MarkLast_FlagsOnlyTheLastResult()
        {
            var results = new List<AuditResult> { Fixable(), Fixable() };
            RewiredHelperAudit.MarkLast(results, requiresConfirmation: true);

            Assert.IsFalse(results[0].RequiresConfirmation);
            Assert.IsTrue(results[1].RequiresConfirmation);
        }

        [Test]
        public void ChecklistKeys_AreScopedToThisProject()
        {
            StringAssert.Contains(PlayerSettings.productGUID.ToString("N"), RewiredHelperChecklistView.PrefKeyPrefix);
        }

        [Test]
        public void ChecklistState_FollowsTheMappedAuditChecks()
        {
            var title = RewiredSetupChecks.CursorImportTitle;
            var pass = new List<AuditResult> { new AuditResult { Title = title, Severity = AuditSeverity.Pass } };
            var fail = new List<AuditResult> { new AuditResult { Title = title, Severity = AuditSeverity.Warning } };

            Assert.AreEqual(RewiredHelperChecklistView.AuditState.Passed, RewiredHelperChecklistView.StateFor("pc_cursor", pass));
            Assert.AreEqual(RewiredHelperChecklistView.AuditState.Failing, RewiredHelperChecklistView.StateFor("pc_cursor", fail));
            Assert.AreEqual(RewiredHelperChecklistView.AuditState.NotAudited, RewiredHelperChecklistView.StateFor("pc_cursor", new List<AuditResult>()));
            Assert.AreEqual(RewiredHelperChecklistView.AuditState.NotAudited, RewiredHelperChecklistView.StateFor("mob_bg", pass));
        }

        [Test]
        public void ChecklistState_NeedsEveryMappedCheckToPass()
        {
            // setup_actions is verified by two checks: one passing alone is not enough.
            var one = new List<AuditResult> { new AuditResult { Title = RewiredSetupChecks.HelperActionsTitle, Severity = AuditSeverity.Pass } };
            Assert.AreEqual(RewiredHelperChecklistView.AuditState.NotAudited, RewiredHelperChecklistView.StateFor("setup_actions", one));
        }

        [Test]
        public void MigrationBackups_GoUnderLibraryNotAssets()
        {
            var backup = RewiredLegacyInputMigrator.BackupPathFor("Assets/_Game/Scripts/MainBase.cs", "20260101-120000");

            Assert.AreEqual("Library/RewiredHelper/Backups/20260101-120000/Assets/_Game/Scripts/MainBase.cs", backup);
            StringAssert.DoesNotStartWith("Assets/", backup);
        }

        [Test]
        public void HelperActionNames_AreTheOnesTheRuntimeReads()
        {
            CollectionAssert.AreEquivalent(new[] { "MenuButton", "BackButton", "MouseLeftButton" }, RewiredUiActionsSetup.HelperActionNames);
        }
    }
}
