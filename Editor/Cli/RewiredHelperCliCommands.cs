using System;
using System.Linq;
using Rewired;
using Unity.Pipeline.Commands;
using UnityEngine;

namespace Wagenheimer.RewiredHelper.Editor.Cli
{
    /// <summary>
    /// Unity CLI (com.unity.pipeline) commands for Rewired Helper:
    /// <c>unity command rewired audit</c>, <c>rewired status</c>,
    /// <c>rewired force-input --type joystick</c>, <c>rewired check-i2-terms</c>,
    /// <c>rewired create-hints</c>, <c>rewired migrate-help --path Assets/.../Main.prefab</c>.
    /// </summary>
    internal static class RewiredHelperCliCommands
    {
        private const string Group = "rewired";

        [CliGroupCommand(Group, "Run the Rewired Helper setup and project audit and return every finding as JSON.",
            Name = "audit", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Audit(CommandContext cmd)
        {
            var results = RewiredHelperAudit.RunAudit();
            cmd.Result.Write(new
            {
                total = results.Count,
                failures = results.Count(r => r.Severity == AuditSeverity.Fail),
                warnings = results.Count(r => r.Severity == AuditSeverity.Warning),
                info = results.Count(r => r.Severity == AuditSeverity.Info),
                passed = results.Count(r => r.Severity == AuditSeverity.Pass),
                items = results.Select(r => new
                {
                    category = r.Category,
                    title = r.Title,
                    severity = r.Severity.ToString(),
                    detail = r.Detail,
                    fixHint = r.FixHint,
                    hasFix = r.Fix != null
                }).ToList()
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Report the active RewiredInputManager state, input device, pause policy, and I2 specialization integration.",
            Name = "status", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Status(CommandContext cmd)
        {
            var manager = RewiredInputManager.Instance;
            bool autoI2 = AppDomain.CurrentDomain.GetAssemblies()
                .Any(a => a.GetType("Wagenheimer.RewiredHelper.I2Integration.AutoRewiredSpecializationManager", false) != null);

            cmd.Result.Write(new
            {
                isPlaying = Application.isPlaying,
                hasInstance = manager != null,
                currentControllerType = manager != null ? manager.CurrentControllerType.ToString() : "None",
                isUsingTouch = RewiredInputManager.IsUsingTouch,
                debugForceControllerType = RewiredInputManager.DebugForceControllerType?.ToString() ?? "auto",
                isSteamDeck = RewiredInputManager.IsSteamDeck,
                isMobilePolicyActive = RewiredInputManager.IsMobilePolicyActive,
                effectiveAppBackgroundMode = manager != null ? manager.EffectiveAppBackgroundMode.ToString() : "Unknown",
                autoI2IntegrationActive = autoI2
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Override the active controller type in the Editor (auto, keyboard, mouse, joystick, or touch/custom) for testing UI and I2 specializations.",
            Name = "force-input", Effect = CommandEffect.Idempotent)]
        internal static ExitCode ForceInput(CommandContext cmd,
            [CliArg("type", "auto, keyboard, mouse, joystick, or custom (touch).")] string type)
        {
            string normalized = (type ?? string.Empty).Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "auto":
                case "none":
                case "":
                    RewiredInputManager.DebugForceControllerType = null;
                    break;
                case "keyboard":
                case "pc":
                    RewiredInputManager.DebugForceControllerType = ControllerType.Keyboard;
                    break;
                case "mouse":
                    RewiredInputManager.DebugForceControllerType = ControllerType.Mouse;
                    break;
                case "joystick":
                case "controller":
                case "gamepad":
                    RewiredInputManager.DebugForceControllerType = ControllerType.Joystick;
                    break;
                case "custom":
                case "touch":
                    RewiredInputManager.DebugForceControllerType = ControllerType.Custom;
                    break;
                default:
                    cmd.Log.Error($"Unknown type '{type}'. Expected: auto, keyboard, mouse, joystick, or touch.");
                    return ExitCode.InvalidUsage;
            }

            cmd.Result.Write(new
            {
                debugForceControllerType = RewiredInputManager.DebugForceControllerType?.ToString() ?? "auto"
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Create the Controller Hints Panel (the standard way to show the gamepad controls) under the RewiredInputManager of the open scene. Does not save the scene.",
            Name = "create-hints", Effect = CommandEffect.Idempotent)]
        internal static ExitCode CreateHints(CommandContext cmd)
        {
            ControllerHintsSetup.CreateInScene();
            var panel = RewiredHelperAudit.FindAll<UI.ControllerHintsPanel>().FirstOrDefault();
            if (panel == null)
            {
                cmd.Log.Error("No RewiredInputManager in the open scene.");
                return ExitCode.InvalidUsage;
            }
            cmd.Result.Write(new { panel = panel.name, hints = panel.Hints.Select(h => new { h.action, h.term, h.label, h.context }).ToList() });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Replace the old Controller Help dialog by the Controller Hints Panel: adds the panel with the lines of the dialog and disconnects the dialog from OnShowControllerHelp, without deleting it. Saves the prefab, not the scene.",
            Name = "migrate-help", Effect = CommandEffect.Idempotent)]
        internal static ExitCode MigrateHelp(CommandContext cmd,
            [CliArg("path", "Prefab with the RewiredInputManager. Empty: the manager of the open scene, or the prefab it comes from.")] string path = "")
        {
            var report = ControllerHintsSetup.Migrate(path);
            if (report.Error != null)
            {
                cmd.Log.Error(report.Error);
                return ExitCode.InvalidUsage;
            }
            cmd.Result.Write(new
            {
                where = report.Where,
                createdPanel = report.CreatedPanel,
                hintsFromDialog = report.HintsFromDialog,
                disconnected = report.Disconnected,
                kept = report.Kept,
                reviewByHand = report.CodeToReview
            });
            return ExitCode.Success;
        }

        [CliGroupCommand(Group, "Verify that every I2 Localization term required by Rewired Helper exists in I2Languages.",
            Name = "check-i2-terms", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode CheckI2Terms(CommandContext cmd)
        {
            bool ok = DefaultSetupGenerator.AllI2TermsExist(out int missingCount, out var missingTerms);
            cmd.Result.Write(new
            {
                ok,
                missingCount,
                missingTerms
            });
            return ExitCode.Success;
        }
    }
}
