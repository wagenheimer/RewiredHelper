using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Wagenheimer.RewiredHelper.Editor
{
    /// <summary>
    /// Detects and migrates legacy manual Escape/Return input handling typically found in
    /// <c>MainBase.cs</c> or <c>Main.cs</c>.
    /// <para>
    /// <see cref="RewiredInputManager"/> already handles Escape/Return routing to modal dialogs
    /// (<c>Dialogs.Modals</c>), <see cref="EscapeButton"/>, and <see cref="ReturnEscapeEvent"/>
    /// for both keyboard and gamepad. Leaving the legacy block active causes duplicate events and
    /// double-clicking dialog buttons.
    /// </para>
    /// </summary>
    public static class RewiredLegacyInputMigrator
    {
        private const string MenuPath = RewiredHelperMenu.MigrateLegacyMainInput;

        // Matches the standard MainBase.cs block containing !Main.main.IsUiBlocked and both Escape and Return blocks.
        private static readonly Regex LegacyMainBaseBlock = new Regex(
            @"(?<indent>[ \t]*)if\s*\(\s*!Main\.main\.IsUiBlocked\s*\)\s*\{[ \t]*\r?\n" +
            @"(?:[ \t]*\r?\n)*" +
            @"[ \t]*if\s*\(\s*Input\.GetKeyDown\s*\(\s*KeyCode\.Escape\s*\)[\s\S]*?ReturnEscapeEvent\.EscapePressed\s*=\s*true;\s*\}[ \t]*\r?\n" +
            @"(?:[ \t]*\r?\n)*" +
            @"[ \t]*if\s*\(\s*Input\.GetKeyDown\s*\(\s*KeyCode\.Return\s*\)[\s\S]*?ReturnEscapeEvent\.OkPressed\s*=\s*true;\s*\}[ \t]*\r?\n" +
            @"[ \t]*\}",
            RegexOptions.Compiled);

        // Matches standalone Escape & Return pairs with ReturnEscapeEvent flags even if not wrapped in !IsUiBlocked.
        private static readonly Regex LegacyEscapeReturnPair = new Regex(
            @"(?<indent>[ \t]*)if\s*\(\s*Input\.GetKeyDown\s*\(\s*KeyCode\.Escape\s*\)[\s\S]*?ReturnEscapeEvent\.EscapePressed\s*=\s*true;\s*\}[ \t]*\r?\n" +
            @"(?:[ \t]*\r?\n)*" +
            @"[ \t]*if\s*\(\s*Input\.GetKeyDown\s*\(\s*KeyCode\.Return\s*\)[\s\S]*?ReturnEscapeEvent\.OkPressed\s*=\s*true;\s*\}",
            RegexOptions.Compiled);

        // Matches individual legacy Escape block with Dialogs.Modals or ReturnEscapeEvent.
        private static readonly Regex LegacyEscapeBlock = new Regex(
            @"(?<indent>[ \t]*)if\s*\(\s*Input\.GetKeyDown\s*\(\s*KeyCode\.Escape\s*\)[\s\S]*?(?:ReturnEscapeEvent\.EscapePressed\s*=\s*true|Dialogs\.Modals[\s\S]*?Invoke\(\))\s*;?\s*\}",
            RegexOptions.Compiled);

        // Matches individual legacy Return block with Dialogs.Modals or ReturnEscapeEvent.
        private static readonly Regex LegacyReturnBlock = new Regex(
            @"(?<indent>[ \t]*)if\s*\(\s*Input\.GetKeyDown\s*\(\s*KeyCode\.Return\s*\)[\s\S]*?(?:ReturnEscapeEvent\.OkPressed\s*=\s*true|Dialogs\.Modals[\s\S]*?Invoke\(\))\s*;?\s*\}",
            RegexOptions.Compiled);

        [MenuItem(MenuPath, priority = RewiredHelperMenu.MigrateLegacyMainInputPriority)]
        public static void MenuMigrateProject() => MigrateWithConfirmation(ProjectInputScanner.FindRawInput());

        /// <summary>
        /// Lists the files that will change and asks before rewriting any of them. Used by the menu and by the
        /// Setup Audit fix button, so a script is never edited without the user seeing which ones first.
        /// </summary>
        public static void MigrateWithConfirmation(List<InputCodeHit> hits)
        {
            if (hits == null || hits.Count == 0)
            {
                EditorUtility.DisplayDialog("Rewired Helper",
                    "No script under Assets reads Escape/Return by hand: RewiredInputManager already owns them.", "OK");
                return;
            }

            var filePaths = hits.Select(h => h.Path).Distinct().ToList();
            if (!EditorUtility.DisplayDialog("Comment Out Legacy Escape/Return Input",
                    $"{filePaths.Count} script(s) read Escape/Return directly:\n\n" +
                    string.Join("\n", filePaths.Take(8).Select(p => "\u2022 " + Path.GetFileName(p))) +
                    (filePaths.Count > 8 ? $"\n\u2026 and {filePaths.Count - 8} more" : "") + "\n\n" +
                    "RewiredInputManager already closes modals and presses EscapeButton/ReturnEscapeEvent for keyboard and gamepad, " +
                    "so these blocks fire the same button twice.\n\n" +
                    "The standard blocks are commented out (not deleted). A copy of each original file goes to " +
                    BackupRoot + "/.",
                    "Comment Out", "Cancel"))
                return;

            MigrateHits(hits);
        }

        /// <summary>
        /// Pure helper: analyzes <paramref name="sourceText"/> and produces <paramref name="migratedText"/>
        /// with the legacy Escape/Return blocks commented out. Returns true if changes were made.
        /// </summary>
        public static bool TryMigrateScriptText(string sourceText, out string migratedText)
        {
            migratedText = sourceText;
            if (string.IsNullOrEmpty(sourceText)) return false;

            bool changed = false;

            // 1. Try full MainBase block (!IsUiBlocked + Escape + Return)
            if (LegacyMainBaseBlock.IsMatch(migratedText))
            {
                migratedText = LegacyMainBaseBlock.Replace(migratedText, m =>
                {
                    string ind = m.Groups["indent"].Value;
                    return $"{ind}// [RewiredHelper Migration] Manual Escape/Return handling disabled here.\n" +
                           $"{ind}// RewiredInputManager already closes modals (Dialogs.Modals) and presses EscapeButton /\n" +
                           $"{ind}// ReturnEscapeEvent for both keyboard and gamepad.\n" +
                           $"{ind}/*\n{m.Value}\n{ind}*/";
                });
                changed = true;
            }
            // 2. Try Escape + Return pair
            else if (LegacyEscapeReturnPair.IsMatch(migratedText))
            {
                migratedText = LegacyEscapeReturnPair.Replace(migratedText, m =>
                {
                    string ind = m.Groups["indent"].Value;
                    return $"{ind}// [RewiredHelper Migration] Manual Escape/Return handling disabled here.\n" +
                           $"{ind}// RewiredInputManager already closes modals (Dialogs.Modals) and presses EscapeButton /\n" +
                           $"{ind}// ReturnEscapeEvent for both keyboard and gamepad.\n" +
                           $"{ind}/*\n{m.Value}\n{ind}*/";
                });
                changed = true;
            }
            else
            {
                // 3. Try individual Escape / Return blocks
                if (LegacyEscapeBlock.IsMatch(migratedText))
                {
                    migratedText = LegacyEscapeBlock.Replace(migratedText, m =>
                    {
                        string ind = m.Groups["indent"].Value;
                        return $"{ind}// [RewiredHelper Migration] Manual Escape disabled (handled by RewiredInputManager):\n" +
                               $"{ind}/*\n{m.Value}\n{ind}*/";
                    });
                    changed = true;
                }

                if (LegacyReturnBlock.IsMatch(migratedText))
                {
                    migratedText = LegacyReturnBlock.Replace(migratedText, m =>
                    {
                        string ind = m.Groups["indent"].Value;
                        return $"{ind}// [RewiredHelper Migration] Manual Return disabled (handled by RewiredInputManager):\n" +
                               $"{ind}/*\n{m.Value}\n{ind}*/";
                    });
                    changed = true;
                }
            }

            return changed;
        }

        /// <summary>Backups live in Library so Unity never imports them as assets (a .bak under Assets gets a .meta and shows up in the Project).</summary>
        internal const string BackupRoot = "Library/RewiredHelper/Backups";

        /// <summary>Where the original of <paramref name="assetPath"/> is copied before a migration run stamped <paramref name="stamp"/>.</summary>
        internal static string BackupPathFor(string assetPath, string stamp)
        {
            var relative = assetPath.Replace('\\', '/');
            var projectRoot = Path.GetDirectoryName(Application.dataPath)?.Replace('\\', '/') + "/";
            if (relative.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)) relative = relative.Substring(projectRoot.Length);
            return $"{BackupRoot}/{stamp}/{relative}";
        }

        /// <summary>
        /// Migrates all files identified by <paramref name="hits"/> without asking (automation and tests).
        /// Copies each original under <see cref="BackupRoot"/> and refreshes the AssetDatabase.
        /// </summary>
        public static void MigrateHits(List<InputCodeHit> hits)
        {
            if (hits == null || hits.Count == 0) return;

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var migratedFiles = new List<string>();
            string backupFolder = null;

            foreach (var path in hits.Select(h => h.Path).Distinct())
            {
                if (!File.Exists(path)) continue;

                try
                {
                    string text = File.ReadAllText(path);
                    if (!TryMigrateScriptText(text, out string newText)) continue;

                    var backup = BackupPathFor(path, stamp);
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    File.Copy(path, backup, true);
                    backupFolder = $"{BackupRoot}/{stamp}";

                    File.WriteAllText(path, newText);
                    migratedFiles.Add(Path.GetFileName(path));
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[RewiredHelper] Could not migrate '{path}': {ex.Message}");
                }
            }

            if (migratedFiles.Count > 0)
            {
                AssetDatabase.Refresh();
                Debug.Log($"[RewiredHelper] Commented out legacy Escape/Return input in {string.Join(", ", migratedFiles)}. Originals: {backupFolder}");
                if (!Application.isBatchMode)
                    EditorUtility.DisplayDialog("Legacy Input Commented Out",
                        "Manual Escape/Return handling commented out in:\n\u2022 " + string.Join("\n\u2022 ", migratedFiles) +
                        $"\n\nOriginals saved in {backupFolder}.\nRewiredInputManager is now the only thing handling Escape and Return.", "OK");
            }
            else if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Rewired Helper",
                    "No standard MainBase-style block was found to comment out automatically.\n" +
                    "Use the AI prompt (\U0001F916 in the Dashboard) for scripts with custom logic.", "OK");
            }
        }

        /// <summary>
        /// Generates a ready-to-paste instruction for an AI coding assistant (Antigravity, Claude, Copilot).
        /// </summary>
        public static string BuildAiPrompt(List<InputCodeHit> hits)
        {
            string filesList = hits != null && hits.Count > 0
                ? string.Join("\n", hits.Select(h => $"• {h.ScriptName} (linha {h.Line}): `{h.Snippet}`"))
                : "• MainBase.cs / Main.cs";

            return
                "Neste projeto Unity, remova ou comente o tratamento manual de 'KeyCode.Escape' e 'KeyCode.Return' " +
                "presente no(s) script(s) abaixo, pois o pacote 'com.wagenheimer.rewiredhelper' já gerencia nativamente " +
                "o fechamento de modais (Dialogs.Modals), os botões EscapeButton e os eventos ReturnEscapeEvent tanto para teclado quanto para gamepads.\n\n" +
                "Problema resolvido:\n" +
                "Quando MainBase.Update() e RewiredInputManager processam Escape/Return simultaneamente, os botões recebem duplo clique no mesmo frame " +
                "(fechando dois diálogos de uma vez ou confirmando e fechando a tela de trás).\n\n" +
                "Arquivos detectados com leitura direta:\n" +
                filesList + "\n\n" +
                "Instruções para a IA:\n" +
                "1. Abra o arquivo indicado e localize no Update() o bloco similar a:\n" +
                "   if (!Main.main.IsUiBlocked)\n" +
                "   {\n" +
                "       if (Input.GetKeyDown(KeyCode.Escape) || ...)\n" +
                "       {\n" +
                "           if (Dialogs.Modals.Count > 0 ...) Dialogs.Modals[...].EscapeButton.onClick.Invoke();\n" +
                "           else ReturnEscapeEvent.EscapePressed = true;\n" +
                "       }\n" +
                "       if (Input.GetKeyDown(KeyCode.Return))\n" +
                "       {\n" +
                "           if (Dialogs.Modals.Count > 0 ...) Dialogs.Modals[...].OkButton.onClick.Invoke();\n" +
                "           else ReturnEscapeEvent.OkPressed = true;\n" +
                "       }\n" +
                "   }\n" +
                "2. Remova ou comente esse trecho manual.\n" +
                "3. Para manter a verificação de UI bloqueada, certifique-se de que o RewiredInputManager foi configurado no Awake/Start com:\n" +
                "   RewiredInputManager.Configure(uiBlocker: () => Main.main != null && Main.main.IsUiBlocked);\n" +
                "4. Salve e valide executando 'Tools > Wagenheimer > Rewired Helper > Verify Setup'.";
        }
    }
}

