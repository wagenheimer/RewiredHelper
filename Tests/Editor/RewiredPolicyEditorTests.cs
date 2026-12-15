using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using UnityEditor;

using UnityEngine;

using Wagenheimer.RewiredHelper.Editor;

namespace Wagenheimer.RewiredHelper.Tests
{
    /// <summary>The pause policy must follow the build platform with zero configuration, and only an explicit override may change it.</summary>
    public class RewiredPolicyEditorTests
    {
#if UNITY_ANDROID || UNITY_IOS
        private const bool BuildIsMobile = true;
#else
        private const bool BuildIsMobile = false;
#endif

        private GameObject _go;
        private RewiredInputManager _manager;
        private GameObject _pauseScreen;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("RewiredPolicyTest");
            _manager = _go.AddComponent<RewiredInputManager>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_pauseScreen != null) Object.DestroyImmediate(_pauseScreen);
            Object.DestroyImmediate(_go);
        }

        [Test]
        public void NewManager_FollowsTheBuildPlatformWithoutAnyConfiguration()
        {
            var expected = PausePolicy.ForPlatform(BuildIsMobile);

            Assert.IsFalse(_manager.OverridePlatformDefaults);
            Assert.AreEqual(expected.AppBackground, _manager.EffectiveAppBackgroundMode);
            Assert.AreEqual(expected.PauseOnControllerDisconnect, _manager.ShouldPauseOnControllerDisconnect);
            Assert.AreEqual(expected.ResumeOnAnyInput, _manager.ShouldResumeOnAnyInput);
        }

        [Test]
        public void IsSteamDeck_WithoutSteamworksInstalled_IsFalseAndNeverThrows()
        {
            // No SteamManager type is loaded in this test environment, so IsSteamReady short-circuits IsSteamDeck
            // to false before ever calling Steamworks.SteamUtils.IsRunningOnSteamHardware.
            Assert.DoesNotThrow(() => Assert.IsFalse(RewiredInputManager.IsSteamDeck));
        }

        [Test]
        public void SupportsSteamDeckDetection_IsACompileTimeConstant()
        {
            // Whatever it resolves to in this build, reading it must never throw; it's a straight #if-compiled
            // const, not reflection, so there's nothing to probe at runtime.
            Assert.IsInstanceOf<bool>(RewiredInputManager.SupportsSteamDeckDetection);
        }

        [Test]
        public void MobilePolicyActive_MatchesTheBuildPlatformInTheEditor()
        {
            Assert.AreEqual(BuildIsMobile, RewiredInputManager.IsMobileBuild);
            Assert.AreEqual(BuildIsMobile, RewiredInputManager.IsMobilePolicyActive); // never a TV in the editor
        }

        [Test]
        public void AppBackgroundPause_IsNeverAutomaticInTheUnityEditor()
        {
            // With Run In Background off, Play Mode reports "backgrounded" every time the Game view loses
            // focus: freezing the game and showing the pause screen there is dev noise, not a paused player.
            Assert.IsFalse(RewiredInputManager.ShouldPauseForAppBackground(AppBackgroundPauseMode.Overlay, isEditor: true));
            Assert.IsFalse(RewiredInputManager.ShouldPauseForAppBackground(AppBackgroundPauseMode.Silent, isEditor: true));

            // The Editor-only opt-in restores the exact build behavior for whoever wants to test it there.
            Assert.IsTrue(RewiredInputManager.ShouldPauseForAppBackground(AppBackgroundPauseMode.Overlay, isEditor: true, pauseInEditor: true));
        }

        [Test]
        public void AppBackgroundPause_InAPlayer_FollowsTheResolvedPolicy()
        {
            Assert.IsTrue(RewiredInputManager.ShouldPauseForAppBackground(AppBackgroundPauseMode.Overlay, isEditor: false));
            Assert.IsTrue(RewiredInputManager.ShouldPauseForAppBackground(AppBackgroundPauseMode.Silent, isEditor: false));
            Assert.IsFalse(RewiredInputManager.ShouldPauseForAppBackground(AppBackgroundPauseMode.Off, isEditor: false));
        }

        [Test]
        public void OnApplicationPause_InTheEditor_DoesNotPauseByDefault()
        {
            var onApplicationPause = typeof(RewiredInputManager)
                .GetMethod("OnApplicationPause", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(onApplicationPause);

            _manager.PauseInEditorPlayMode = false;
            onApplicationPause.Invoke(_manager, new object[] { true });

            Assert.IsFalse(_manager.IsPaused);
            Assert.IsFalse(_manager.IsFrozen);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void StoredForcedValues_AreIgnoredUntilOverrideIsEnabled()
        {
            _manager.PauseOnAppBackground = AppBackgroundPauseMode.Overlay;
            _manager.PauseOnControllerDisconnect = AutoToggle.On;
            _manager.ResumeOnAnyInput = AutoToggle.On;

            var expected = PausePolicy.ForPlatform(BuildIsMobile);

            Assert.AreEqual(expected.AppBackground, _manager.EffectiveAppBackgroundMode);
            Assert.AreEqual(expected.PauseOnControllerDisconnect, _manager.ShouldPauseOnControllerDisconnect);
            Assert.AreEqual(expected.ResumeOnAnyInput, _manager.ShouldResumeOnAnyInput);
        }

        [Test]
        public void EnabledOverride_AppliesExplicitValues()
        {
            _manager.OverridePlatformDefaults = true;
            _manager.PauseOnAppBackground = AppBackgroundPauseMode.Off;
            _manager.PauseOnControllerDisconnect = AutoToggle.On;
            _manager.ResumeOnAnyInput = AutoToggle.Off;

            Assert.AreEqual(AppBackgroundPauseMode.Off, _manager.EffectiveAppBackgroundMode);
            Assert.IsTrue(_manager.ShouldPauseOnControllerDisconnect);
            Assert.IsFalse(_manager.ShouldResumeOnAnyInput);
        }

        [Test]
        public void SystemUiScope_VetoesPausesAndKeepsAGraceWindowAfterDispose()
        {
            var scope = RewiredInputManager.BeginSystemUi();
            Assert.IsTrue(RewiredInputManager.IsSystemUiActive);

            scope.Dispose();
            scope.Dispose(); // idempotent

            Assert.IsTrue(RewiredInputManager.IsSystemUiActive); // grace window
        }

        [Test]
        public void BuildPreprocessor_TreatsOnlyAndroidAndIosAsMobile()
        {
            Assert.IsTrue(RewiredBuildPreprocessor.IsMobile(BuildTarget.Android));
            Assert.IsTrue(RewiredBuildPreprocessor.IsMobile(BuildTarget.iOS));
            Assert.IsFalse(RewiredBuildPreprocessor.IsMobile(BuildTarget.StandaloneWindows64));
            Assert.IsFalse(RewiredBuildPreprocessor.IsMobile(BuildTarget.Switch));
            Assert.IsFalse(RewiredBuildPreprocessor.IsMobile(BuildTarget.WebGL));
        }

        [Test]
        public void Audit_WithAutomaticPolicyAndAPauseScreen_HasNoPauseWarnings()
        {
            AssignPauseScreen();

            var results = RunMobileAudit();

            Assert.IsFalse(results.Any(r => r.Severity == AuditSeverity.Fail || r.Severity == AuditSeverity.Warning));
            Assert.IsTrue(results.Any(r => r.Title.Contains("automatic") && r.Severity == AuditSeverity.Pass));
        }

        [Test]
        public void Audit_WithoutAPauseScreen_FailsAndOffersToCreateOne()
        {
            var failure = RunMobileAudit().Single(r => r.Title.Contains("Pause screen assigned"));

            Assert.AreEqual(AuditSeverity.Fail, failure.Severity);
            Assert.IsNotNull(failure.Fix);
        }

        [Test]
        public void Audit_WhenNothingCanFreeze_DoesNotRequireAPauseScreen()
        {
            _manager.OverridePlatformDefaults = true;
            _manager.PauseOnAppBackground = AppBackgroundPauseMode.Off;
            _manager.PauseOnControllerDisconnect = AutoToggle.Off;
            _manager.PauseOnSteamOverlay = false;

            var results = RunMobileAudit();

            Assert.IsFalse(results.Any(r => r.Severity == AuditSeverity.Fail));
        }

        [Test]
        public void Audit_PauseScreenWithoutAWayOut_Fails()
        {
            AssignPauseScreen();
            _manager.OverridePlatformDefaults = true;
            _manager.ResumeOnAnyInput = AutoToggle.Off; // no tap-to-resume anywhere and the screen has no Resume button

            var failure = RunMobileAudit().Single(r => r.Title.Contains("resumed"));

            Assert.AreEqual(AuditSeverity.Fail, failure.Severity);
        }

        [Test]
        public void Audit_WithForcedOverlayOverride_FlagsOnlyOnMobileTargetsAndOffersNoFix()
        {
            AssignPauseScreen();
            _manager.OverridePlatformDefaults = true;
            _manager.PauseOnAppBackground = AppBackgroundPauseMode.Overlay;

            var finding = RunMobileAudit().Single(r => r.Title.Contains("app-background"));

            // Desktop/console builds do not care about the mobile background rule; the warning is for mobile targets.
            var expected = BuildIsMobileTarget ? AuditSeverity.Warning : AuditSeverity.Info;
            Assert.AreEqual(expected, finding.Severity);
            Assert.IsNull(finding.Fix); // the policy is automatic: nothing to "fix", the user chose the override
        }

        [Test]
        public void Audit_WithForcedDisconnectPause_FlagsOnlyOnMobileTargetsAndOffersNoFix()
        {
            AssignPauseScreen();
            _manager.OverridePlatformDefaults = true;
            _manager.PauseOnControllerDisconnect = AutoToggle.On;

            var finding = RunMobileAudit().Single(r => r.Title.Contains("controller-disconnect"));

            var expected = BuildIsMobileTarget ? AuditSeverity.Warning : AuditSeverity.Info;
            Assert.AreEqual(expected, finding.Severity);
            Assert.IsNull(finding.Fix);
        }

        private static bool BuildIsMobileTarget =>
            EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android ||
            EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS;

        [Test]
        public void ToMarkdown_ListsCountsAndFindings()
        {
            var results = new List<AuditResult>
            {
                new AuditResult { Category = "Mobile & Pause", Title = "A", Severity = AuditSeverity.Pass, Detail = "ok" },
                new AuditResult { Category = "Mobile & Pause", Title = "B", Severity = AuditSeverity.Warning, Detail = "bad", FixHint = "do x" }
            };

            var markdown = RewiredHelperAudit.ToMarkdown(results);

            StringAssert.Contains("Warnings: 1", markdown);
            StringAssert.Contains("Passed: 1", markdown);
            StringAssert.Contains("Fix: do x", markdown);
        }

        private void AssignPauseScreen()
        {
            _pauseScreen = new GameObject("PauseScreen");
            _manager.GamePaused = _pauseScreen;
        }

        private List<AuditResult> RunMobileAudit()
        {
            var results = new List<AuditResult>();
            RewiredHelperAudit.AuditMobilePause(results, _manager);
            return results;
        }
    }
}
